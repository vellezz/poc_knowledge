import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Ask } from '../core/ui';
import { type Call, fakeApi, refusal } from '../fake-api.fixture';
import { MaterialEditor } from './material-editor';

const VERSION = {
  id: 'v1', contentId: 'c1', language: 'pl', versionNo: 3, state: 'draft', title: 'Sen', summary: null, durationSec: null, level: null, ageBand: null,
  reviewComment: 'Popraw źródła', reviewDueAt: '2027-01-15T00:00:00+00:00', isMajorChange: false, isStale: false, completionPercent: 90 as number | null, completionMinSec: null,
  minAppVersion: null, allowOffline: false, offlineSizeBytes: null, bodyMarkdown: '', bodyText: '', rowVersion: 'R1',
  bodyJson: '{"schemaVersion":1,"blocks":[{"type":"paragraph","spans":[{"text":"Treść."}]}]}',
  experiences: ['mental'], tags: ['sen'], persons: [], sources: [], followUps: [], requiredQuizCodes: [], references: [], mediaCodes: [],
};
const SUMMARY = { id: 'v1', language: 'pl', versionNo: 3, state: 'draft', title: 'Sen', experiences: ['mental'] };
const PUT = 'PUT /v1/materials/editorial/versions/v1';

async function open(answers: Record<string, unknown>, version: Partial<typeof VERSION> & Record<string, unknown> = {}, scopes?: string) {
  const calls = fakeApi({
    'GET /v1/materials/editorial/versions/v1': { ...VERSION, ...version },
    'GET /v1/materials/editorial/contents/c1': { id: 'c1', type: 'article', versions: [SUMMARY] },
    ...answers,
  }, scopes);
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

  it('says what is missing before the review and leads there', async () => {
    const { calls, page, press, button, rename } = await open({}, { title: '', bodyJson: '{"schemaVersion":1,"blocks":[]}', experiences: [], completionPercent: null });
    const gaps = () => [...page.querySelectorAll('#version-gaps button')].map(one => one.textContent);
    expect(gaps()).toEqual(['Wpisz tytuł', 'Napisz treść', 'Wybierz experience', 'Ustaw warunek ukończenia']);
    await press('Wyślij do recenzji');
    expect(TestBed.inject(Ask).question()).toBeNull();
    expect(calls.some(call => call.key.endsWith('/transitions'))).toBe(false);

    await press('Wpisz tytuł');
    expect(document.activeElement === page.querySelector('input.title') || !page.isConnected).toBe(true);
    await press('Ustaw warunek ukończenia');
    expect(page.querySelector('[role=tab][aria-selected=true]')!.textContent).toBe('Ukończenie');
    await rename('Sen');
    expect(button('Do uzupełnienia: 3')).toBeDefined();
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
    const { screen, rename, settle } = await open({});
    expect(await screen.canLeave()).toBe(true);
    await rename('Inny');
    const leaving = screen.canLeave();
    await settle();
    expect(TestBed.inject(Ask).question()?.title).toBe('Wyjść bez zapisania?');
    TestBed.inject(Ask).close(null);
    expect(await leaving).toBe(false);
  });

  const PUBLISHED = { ...SUMMARY, id: 'v0', versionNo: 2, state: 'published' };
  const TWO = { id: 'c1', type: 'article', versions: [PUBLISHED, SUMMARY] };
  const CONTENT = 'GET /v1/materials/editorial/contents/c1';

  it('shows only the steps the token allows', async () => {
    const author = await open({}, { state: 'in_review' }, 'materials.content.read materials.content.write');
    expect(author.button('Zatwierdź')).toBeUndefined();
    expect(author.button('Usuń materiał')).toBeUndefined();
    TestBed.resetTestingModule();
    const reviewer = await open({}, {}, 'materials.content.read materials.content.review');
    expect(reviewer.button('Wyślij do recenzji')).toBeUndefined();
    expect(reviewer.page.querySelector<HTMLInputElement>('input.title')!.readOnly).toBe(true);
  });

  it('lists every version of the language and compares the draft with the published one', async () => {
    const { page } = await open({ [CONTENT]: TWO });
    expect([...page.querySelectorAll('select.versions option')].map(option => option.textContent)).toEqual(['wersja 3 · szkic', 'wersja 2 · opublikowana']);
    expect(page.querySelector('.version-bar a.button')!.getAttribute('href')).toContain('/materials/c1/compare?left=v0&right=v1');
  });

  it('discards a draft without asking about its unsaved changes and opens the version before it', async () => {
    const { calls, press, rename, settle } = await open({
      [CONTENT]: TWO,
      'DELETE /v1/materials/editorial/versions/v1': new Response(null, { status: 204 }),
      'GET /v1/materials/editorial/versions/v0': { ...VERSION, id: 'v0', versionNo: 2, state: 'published' },
    });
    await rename('Niepotrzebne');
    await press('Porzuć szkic');
    TestBed.inject(Ask).close('');
    await settle();
    expect(calls.some(call => call.key === 'DELETE /v1/materials/editorial/versions/v1')).toBe(true);
    expect(TestBed.inject(Ask).question()).toBeNull();
    expect(TestBed.inject(Router).url).toBe('/materials/c1/v0');
  });

  it('does not offer discarding the only version; the whole material can be deleted', async () => {
    const { calls, press, button, settle } = await open({
      'DELETE /v1/materials/editorial/contents/c1': new Response(null, { status: 204 }),
      'GET /v1/materials/editorial/contents': { items: [] },
    });
    expect(button('Porzuć szkic')).toBeUndefined();
    await press('Usuń materiał');
    TestBed.inject(Ask).close('');
    await settle();
    expect(calls.some(call => call.key === 'DELETE /v1/materials/editorial/contents/c1')).toBe(true);
    expect(TestBed.inject(Router).url).toBe('/materials');
  });

  it('leads a stale translation to the change of its source and confirms it', async () => {
    const version = { language: 'en', isStale: true, sourceVersionId: 'p1' };
    const pl = (id: string, versionNo: number, state: string) => ({ ...SUMMARY, id, versionNo, state });
    const { calls, page, press } = await open(
      {
        [CONTENT]: { id: 'c1', type: 'article', versions: [pl('p1', 1, 'withdrawn'), pl('p2', 2, 'published'), pl('p3', 3, 'draft'), { ...SUMMARY, language: 'en' }] },
        'POST /v1/materials/editorial/versions/v1/confirm-translation': new Response(null, { status: 204 }),
      },
      version,
    );
    expect(page.querySelector('.comment.stale a')!.getAttribute('href')).toContain('left=p1&right=p2');
    await press('Tłumaczenie jest aktualne');
    expect(calls.some(call => call.key === 'POST /v1/materials/editorial/versions/v1/confirm-translation')).toBe(true);
  });

  it('saves a draft on its own after a pause and keeps what was typed meanwhile', async () => {
    let answer = (_: unknown) => {};
    const { calls, page, rename, settle } = await open({ [PUT]: () => new Promise(resolve => (answer = resolve)) });
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'], shouldAdvanceTime: true, advanceTimeDelta: 20 });
    try {
      await rename('Sen 2');
      await vi.advanceTimersByTimeAsync(21_000);
      expect(calls.filter(call => call.key === PUT).map(call => call.body.title)).toEqual(['Sen 2']);
      await rename('Sen 23');
      answer({ rowVersion: 'R2' });
      await settle();
      expect(page.querySelector<HTMLInputElement>('input.title')!.value).toBe('Sen 23');
      expect(page.textContent).toContain('Niezapisane zmiany');
    } finally {
      vi.useRealTimers();
    }
  });

  it('shows the text as a reader gets it, with nothing to edit', async () => {
    const { page, press } = await open({});
    await press('Podgląd');
    expect(page.querySelector('.preview-head h1')!.textContent).toBe('Sen');
    expect(page.querySelector('.tiptap')!.getAttribute('contenteditable')).toBe('false');
    await press('Zamknij podgląd');
    expect(page.querySelector('.tiptap')!.getAttribute('contenteditable')).toBe('true');
  });
});
