import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { Ask } from '../core/ui';
import { type Call, fakeApi, refusal } from '../fake-api.fixture';
import { DictionaryScreen } from './dictionary-screen';

const TAGS = 'GET /v1/materials/editorial/tags';
const NAMES: Record<string, string> = { pl: 'Sen', en: 'Sleep' };

async function open(answers: Record<string, unknown> = {}) {
  const calls = fakeApi({
    [TAGS]: ({ url }: Call) => {
      const language = url.searchParams.get('language')!;
      return { items: [{ code: 'sen', language, name: NAMES[language] }] };
    },
    ...answers,
  });
  const harness = await RouterTestingHarness.create();
  const screen = await harness.navigateByUrl('/dictionaries/tags', DictionaryScreen);
  const page = harness.routeNativeElement!;
  const settle = async () => {
    for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve)).then(() => harness.fixture.whenStable());
  };
  await settle();
  const button = (label: string) => [...page.querySelectorAll('button')].find(one => one.textContent?.trim() === label)!;
  return {
    calls,
    page,
    screen,
    settle,
    press: async (label: string) => {
      button(label).click();
      await settle();
    },
    fill: async (at: number, value: string) => {
      const field = page.querySelectorAll<HTMLInputElement>('form input')[at];
      field.value = value;
      field.dispatchEvent(new Event('input'));
      await settle();
    },
    field: (at: number) => page.querySelectorAll<HTMLInputElement>('form input')[at],
    written: () => calls.filter(call => !call.key.startsWith('GET')),
  };
}

describe('dictionaries', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('shows a position in every language and saves the one being edited', async () => {
    const { page, press, fill, field, written } = await open({ 'PUT /v1/materials/editorial/tags/sen/en': {} });
    expect([...page.querySelectorAll('tbody td')].map(cell => cell.textContent)).toEqual(['sen', 'Sen', 'Sleep']);
    await press('sen');
    await press('angielski');
    expect(field(0).value).toBe('Sleep');
    await fill(0, 'Sleeping');
    await press('Zapisz');
    expect(written().map(({ key, body }) => [key, body])).toEqual([['PUT /v1/materials/editorial/tags/sen/en', { name: 'Sleeping' }]]);
    expect(page.querySelector('tbody')!.textContent).toContain('Sleeping');
  });

  it('does not overwrite a position when a new one gets its code', async () => {
    const { page, press, fill, written } = await open();
    await press('Dodaj tag');
    await fill(0, 'sen');
    await fill(1, 'Inny');
    await press('Zapisz');
    expect(written()).toEqual([]);
    expect(page.textContent).toContain('Kod „sen” już istnieje');
  });

  it('asks before unsaved texts are lost', async () => {
    const { screen, press, fill, field, settle } = await open();
    await press('sen');
    await fill(0, 'Inny');
    await press('angielski');
    TestBed.inject(Ask).close(null);
    await settle();
    expect(field(0).value).toBe('Inny');
    const leaving = screen.canLeave();
    TestBed.inject(Ask).close('');
    expect(await leaving).toBe(true);
  });

  it('says why a used position stays', async () => {
    const { page, press, settle } = await open({
      'DELETE /v1/materials/editorial/tags/sen/pl': () => refusal(409, { code: 'in_use', detail: 'Tag jest używany.' }),
    });
    await press('sen');
    await press('Usuń w tym języku');
    TestBed.inject(Ask).close('');
    await settle();
    expect(page.textContent).toContain('Tag jest używany.');
    expect(page.querySelector('tbody')!.textContent).toContain('Sen');
  });
});
