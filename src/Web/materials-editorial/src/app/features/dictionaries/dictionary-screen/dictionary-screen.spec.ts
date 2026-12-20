import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { Ask } from '../../../core/ask';
import { type Call, fakeApi, refusal } from '../../../testing/fake-api.fixture';
import { DictionaryScreen } from './dictionary-screen';

const DICTIONARY = '/v1/materials/editorial';
const NAMES: Record<string, string> = { pl: 'Sen', en: 'Sleep' };

async function open(answers: Record<string, unknown> = {}, kind = 'tags') {
  const calls = fakeApi({
    [`GET ${DICTIONARY}/tags`]: ({ url }: Call) => {
      const language = url.searchParams.get('language')!;
      return { items: [{ code: 'sen', language, name: NAMES[language] }, ...(language === 'pl' ? [{ code: 'stres', language, name: 'Stres' }] : [])] };
    },
    [`GET ${DICTIONARY}/terms`]: { items: [] },
    ...answers,
  });
  const harness = await RouterTestingHarness.create();
  const screen = await harness.navigateByUrl(`/dictionaries/${kind}`, DictionaryScreen);
  const page = harness.routeNativeElement!;
  const settle = async () => {
    for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve)).then(() => harness.fixture.whenStable());
  };
  await settle();
  const name = (at: number) => page.querySelectorAll<HTMLInputElement>('tbody input')[at];
  return {
    page,
    screen,
    settle,
    name,
    names: () => [...page.querySelectorAll<HTMLInputElement>('tbody input')].map(({ value }) => value),
    press: async (label: string) => {
      [...page.querySelectorAll('button')].find(one => one.textContent?.trim() === label)!.click();
      await settle();
    },
    enter: async (at: number) => {
      name(at).dispatchEvent(new Event('focus'));
      await settle();
    },
    type: async (field: HTMLInputElement | HTMLTextAreaElement, value: string) => {
      field.value = value;
      field.dispatchEvent(new Event('input'));
      field.dispatchEvent(new Event('change'));
      await settle();
    },
    answer: async (value: string | null) => {
      TestBed.inject(Ask).close(value);
      await settle();
    },
    written: () => calls.filter(({ key }) => !key.startsWith('GET')).map(({ key, body }) => [key, body]),
  };
}

describe('dictionaries', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('shows every language side by side and saves a name when the field is left', async () => {
    const { names, name, enter, type, written } = await open({ [`PUT ${DICTIONARY}/tags/stres/en`]: {} });
    expect(names()).toEqual(['Sen', 'Sleep', 'Stres', '']);
    expect(name(3).placeholder).toBe('Brakuje');
    await enter(3);
    await type(name(3), 'Stress');
    expect(written()).toEqual([[`PUT ${DICTIONARY}/tags/stres/en`, { name: 'Stress' }]]);
  });

  it('gives a new position a code of its own and shows one that is already there', async () => {
    const { press, answer, written, page } = await open({ [`PUT ${DICTIONARY}/tags/lek-i-napiecie/pl`]: {} });
    await press('Dodaj kategorię');
    await answer('Lęk i napięcie');
    expect(written()).toEqual([[`PUT ${DICTIONARY}/tags/lek-i-napiecie/pl`, { name: 'Lęk i napięcie' }]]);
    await press('Dodaj kategorię');
    await answer('sen');
    expect(written()).toHaveLength(1);
    expect(page.textContent).toContain('„Sen” już jest na liście.');
  });

  it('saves a term once it has an explanation and asks before it is lost', async () => {
    const { page, screen, press, answer, settle, type, written } = await open({ [`PUT ${DICTIONARY}/terms/kortyzol/pl`]: {} }, 'terms');
    await press('Dodaj pojęcie');
    await answer('Kortyzol');
    expect(written()).toEqual([]);
    expect(page.querySelector('aside [role=alert]')!.textContent).toContain('Napisz wyjaśnienie');

    const leaving = screen.canLeave();
    await settle();
    await answer(null);
    expect(await leaving).toBe(false);

    await type(page.querySelector('aside textarea')!, 'Hormon stresu.');
    expect(written()).toEqual([[`PUT ${DICTIONARY}/terms/kortyzol/pl`, { name: 'Kortyzol', definition: 'Hormon stresu.' }]]);
    expect(await screen.canLeave()).toBe(true);
  });

  it('says why a used position stays', async () => {
    const { page, names, enter, press, answer } = await open({
      [`DELETE ${DICTIONARY}/tags/stres/pl`]: () => refusal(409, { code: 'in_use', detail: 'Kategoria jest używana.' }),
    });
    await enter(2);
    await press('Usuń');
    await answer('');
    expect(page.textContent).toContain('Kategoria jest używana.');
    expect(names()).toContain('Stres');
  });
});
