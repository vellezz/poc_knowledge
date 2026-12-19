import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { Ask } from '../core/ui';
import { type Call, fakeApi, refusal } from '../fake-api.fixture';
import { MaterialEditor } from './material-editor';

const VERSION = {
  id: 'v1', contentId: 'c1', language: 'pl', versionNo: 3, state: 'draft', title: 'Sen', summary: null, durationSec: null, level: null, ageBand: null,
  reviewComment: 'Popraw źródła', reviewDueAt: '2027-01-15T00:00:00+00:00', isMajorChange: false, isStale: false, completionPercent: 90, completionMinSec: null,
  minAppVersion: null, allowOffline: false, offlineSizeBytes: null, bodyMarkdown: '', bodyText: '', rowVersion: 'R1',
  bodyJson: '{"schemaVersion":1,"blocks":[{"type":"paragraph","spans":[{"text":"Treść."}]}]}',
  experiences: ['mental'], tags: ['sen'], persons: [], sources: [], followUps: [], requiredQuizCodes: [], references: [], mediaCodes: [],
};
const SUMMARY = { id: 'v1', language: 'pl', versionNo: 3, state: 'draft', title: 'Sen', experiences: ['mental'] };
const PUT = 'PUT /v1/materials/editorial/versions/v1';

async function open(answers: Record<string, unknown>, version: Partial<typeof VERSION> = {}) {
  const calls = fakeApi({
    'GET /v1/materials/editorial/versions/v1': { ...VERSION, ...version },
    'GET /v1/materials/editorial/contents/c1': { id: 'c1', type: 'article', versions: [SUMMARY] },
    ...answers,
  });
  const harness = await RouterTestingHarness.create();
  const screen = await harness.navigateByUrl('/materials/c1/v1', MaterialEditor);
  const page = harness.routeNativeElement!;
  const settle = async () => {
    for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve)).then(() => harness.fixture.whenStable());
  };
  await settle();
  const button = (label: string) => [...page.querySelectorAll('button')].find(one => one.textContent?.trim() === label || one.getAttribute('aria-label') === label);
  return {
    calls,
    screen,
    page,
    settle,
    button,
    press: async (label: string) => {
      button(label)!.click();
      await settle();
    },
    rename: async (title: string) => {
      const field = page.querySelector<HTMLInputElement>('input.title')!;
      field.value = title;
      field.dispatchEvent(new Event('input'));
      await settle();
    },
  };
}

describe('editor of a material', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('saves the whole draft with the version it read and takes over the new one', async () => {
    const answers = ['R2', 'R3'];
    const { calls, page, press, rename, button } = await open({ [PUT]: () => ({ rowVersion: answers.shift() }) });
    expect(page.textContent).toContain('Popraw źródła');
    expect(button('Zapisz')!.disabled).toBe(true);

    await rename('Sen i zdrowie');
    await press('Zapisz');
    await rename('Sen');
    await press('Zapisz');

    const saves = calls.filter(call => call.key === PUT);
    expect(saves.map(call => call.headers.get('If-Match'))).toEqual(['"R1"', '"R2"']);
    expect(saves[0].body).toMatchObject({
      title: 'Sen i zdrowie', bodyMarkdown: 'Treść.\n', experiences: ['mental'], tags: ['sen'], completionPercent: 90, reviewDueAt: '2027-01-15',
    });
    expect(button('Zapisz')!.disabled).toBe(true);
    expect(page.textContent).toContain('Zapisano');
  });

  it('keeps the text after a conflict and offers the current version', async () => {
    const { page, press, rename, button } = await open({
      [PUT]: () => refusal(409, { code: 'concurrency_conflict', detail: 'Ktoś inny zapisał tę wersję.' }),
    });
    await rename('Moja zmiana');
    await press('Zapisz');
    expect(page.textContent).toContain('Ktoś inny zapisał tę wersję.');
    expect(page.querySelector<HTMLInputElement>('input.title')!.value).toBe('Moja zmiana');
    expect(button('Wczytaj aktualną wersję')).toBeDefined();
  });

  it('saves before sending for review and passes the comment', async () => {
    const { calls, press, rename, settle } = await open({
      [PUT]: { rowVersion: 'R2' },
      'POST /v1/materials/editorial/versions/v1/transitions': { state: 'in_review', rowVersion: 'R3' },
    });
    await rename('Sen 2');
    await press('Wyślij do recenzji');
    TestBed.inject(Ask).close('Gotowe');
    await settle();
    const written = calls.filter((call: Call) => !call.key.startsWith('GET') && !call.key.includes('media'));
    expect(written.map(call => call.key)).toEqual([PUT, 'POST /v1/materials/editorial/versions/v1/transitions']);
    expect(written[1].body).toEqual({ action: 'submit', comment: 'Gotowe' });
  });

  it('does not send for review what could not be saved', async () => {
    const { calls, press, rename, settle } = await open({ [PUT]: () => refusal(400, { code: 'validation_failed', detail: 'Błąd', errors: [] }) });
    await rename('Sen 2');
    await press('Wyślij do recenzji');
    TestBed.inject(Ask).close('');
    await settle();
    expect(calls.some(call => call.key.endsWith('/transitions'))).toBe(false);
  });

  it('shows a published version without a way to change it', async () => {
    const { page, button } = await open({ 'GET /v1/materials/editorial/contents/c1': { id: 'c1', type: 'article', versions: [{ ...SUMMARY, state: 'published' }] } }, { state: 'published' });
    expect(button('Zapisz')).toBeUndefined();
    expect(button('Nowa wersja')).toBeDefined();
    expect(page.querySelector<HTMLInputElement>('input.title')!.readOnly).toBe(true);
    expect(page.querySelector('.tiptap')!.getAttribute('contenteditable')).toBe('false');
  });

  it('asks before leaving unsaved changes', async () => {
    const { screen, rename } = await open({});
    expect(await screen.canLeave()).toBe(true);
    await rename('Inny');
    const leaving = screen.canLeave();
    expect(TestBed.inject(Ask).question()?.title).toBe('Wyjść bez zapisania?');
    TestBed.inject(Ask).close(null);
    expect(await leaving).toBe(false);
  });
});
