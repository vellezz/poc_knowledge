import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Ask } from '../../../core/ask';
import { type Call, fakeApi, refusal, wordsOn } from '../../../testing/fake-api.fixture';
import { MaterialEditor } from './material-editor';

const VERSION = {
  id: 'v1', contentId: 'c1', language: 'pl', versionNo: 3, state: 'draft', title: 'Sen', summary: null, durationSec: null, level: null, ageBand: null,
  reviewComment: 'Popraw źródła', reviewDueAt: '2027-01-15T00:00:00+00:00', isStale: false, completionPercent: 90 as number | null, completionMinSec: null,
  minAppVersion: null, bodyMarkdown: '', bodyText: '', rowVersion: 'R1',
  bodyJson: '{"schemaVersion":1,"blocks":[{"type":"paragraph","spans":[{"text":"Treść."}]}]}',
  experiences: ['mental'], tags: ['sen'], persons: [], sources: [], followUps: [], requiredQuizCodes: [], references: [], mediaCodes: [],
};
const SUMMARY = { id: 'v1', language: 'pl', versionNo: 3, state: 'draft', title: 'Sen', experiences: ['mental'] };
const PUT = 'PUT /v1/materials/editorial/versions/v1';

async function open(answers: Record<string, unknown>, version: Partial<typeof VERSION> & Record<string, unknown> = {}, scopes?: string) {
  const calls = fakeApi({
    'GET /v1/materials/editorial/versions/v1': { ...VERSION, ...version },
    'GET /v1/materials/editorial/contents/c1': { id: 'c1', type: 'article', versions: [SUMMARY] },
    'GET /v1/materials/editorial/versions/v1/workflow-log': { items: [{ fromState: 'in_review', toState: 'draft', userId: 'ewa', at: '2026-12-18T09:00:00Z', comment: 'Popraw źródła' }] },
    ...answers,
  }, scopes);
  const harness = await RouterTestingHarness.create();
  const screen = await harness.navigateByUrl('/materials/c1/v1', MaterialEditor);
  const page = harness.routeNativeElement!;
  const settle = async () => {
    for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve)).then(() => harness.fixture.whenStable());
  };
  await settle();
  const button = (label: string) => [...page.querySelectorAll('button')].find(one => wordsOn(one) === label);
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
      const field = page.querySelector<HTMLTextAreaElement>('.title textarea')!;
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
    expect(button('Zapisz teraz')!.disabled).toBe(true);

    await rename('Sen i zdrowie');
    await press('Zapisz teraz');
    await rename('Sen');
    await press('Zapisz teraz');

    const saves = calls.filter(call => call.key === PUT);
    expect(saves.map(call => call.headers.get('If-Match'))).toEqual(['"R1"', '"R2"']);
    expect(saves[0].body).toMatchObject({
      title: 'Sen i zdrowie', bodyMarkdown: 'Treść.\n', experiences: ['mental'], tags: ['sen'], completionPercent: 90, reviewDueAt: '2027-01-15',
    });
    expect(button('Zapisz teraz')!.disabled).toBe(true);
    expect(page.textContent).toContain('Zapisano');
  });

  it('keeps the text after a conflict and offers the current version', async () => {
    const { page, press, rename, button } = await open({
      [PUT]: () => refusal(409, { code: 'concurrency_conflict', detail: 'Ktoś inny zapisał tę wersję.' }),
    });
    await rename('Moja zmiana');
    await press('Zapisz teraz');
    expect(page.textContent).toContain('Ktoś inny zapisał tę wersję.');
    expect(page.querySelector<HTMLTextAreaElement>('.title textarea')!.value).toBe('Moja zmiana');
    expect(button('Wczytaj aktualną wersję')).toBeDefined();
  });

  it('saves before sending for review and passes the comment', async () => {
    const { calls, press, rename, settle } = await open({
      [PUT]: { rowVersion: 'R2' },
      'POST /v1/materials/editorial/versions/v1/transitions': { state: 'in_review', rowVersion: 'R3' },
    });
    await rename('Sen 2');
    await press('Poproś o sprawdzenie');
    TestBed.inject(Ask).close('Gotowe');
    await settle();
    const written = calls.filter((call: Call) => !call.key.startsWith('GET') && !call.key.includes('media'));
    expect(written.map(call => call.key)).toEqual([PUT, 'POST /v1/materials/editorial/versions/v1/transitions']);
    expect(written[1].body).toEqual({ action: 'submit', comment: 'Gotowe' });
  });

  it('plans the publication of a checked version for an instant', async () => {
    const answers = { 'POST /v1/materials/editorial/versions/v1/transitions': { state: 'approved', rowVersion: 'R2' } };
    const planning = await open(answers, { state: 'approved' });
    const box = planning.page.querySelector<HTMLInputElement>('.plan input')!;
    box.value = '2099-01-03T08:00';
    box.dispatchEvent(new Event('input'));
    await planning.settle();
    await planning.press('Zaplanuj publikację');
    expect(planning.calls.find((call: Call) => call.key.endsWith('/transitions'))!.body).toEqual({ action: 'schedule', publishAt: new Date('2099-01-03T08:00').toISOString() });
  });

  it('shows the plan of a publication and calls it off', async () => {
    const answers = { 'POST /v1/materials/editorial/versions/v1/transitions': { state: 'approved', rowVersion: 'R2' } };
    const planned = await open(answers, { state: 'approved', publishAt: '2099-01-03T08:00:00+00:00', publishBy: 'ewa' });
    expect(planned.page.querySelector('.plan')!.textContent).toContain('Zaplanował(a) ewa');
    await planned.press('Odwołaj termin');
    expect(planned.calls.find((call: Call) => call.key.endsWith('/transitions'))!.body).toEqual({ action: 'unschedule' });
  });

  it('adds a remark to the talk about the version without saving the draft', async () => {
    const { calls, page, press, rename, settle } = await open({ 'POST /v1/materials/editorial/versions/v1/transitions': { state: 'draft', rowVersion: 'R1' } });
    expect(page.querySelector('.talk')!.textContent).toContain('ewa');
    await rename('Sen 2');
    const box = page.querySelector<HTMLTextAreaElement>('.talk textarea')!;
    box.value = 'Poprawione, zerknij.';
    box.dispatchEvent(new Event('input'));
    await settle();
    await press('Dodaj uwagę');
    const written = calls.filter((call: Call) => !call.key.startsWith('GET') && !call.key.includes('media'));
    expect(written.map(call => [call.key, call.body])).toEqual([['POST /v1/materials/editorial/versions/v1/transitions', { action: 'comment', comment: 'Poprawione, zerknij.' }]]);
    expect(calls.filter(call => call.key.endsWith('/workflow-log')).length).toBe(2);
  });

  it('saves what was typed and opens the copy of the material', async () => {
    const { calls, press, rename, settle } = await open({
      [PUT]: { rowVersion: 'R2' },
      'POST /v1/materials/editorial/versions/v1/duplicate': { contentId: 'c2', versionId: 'v9' },
    });
    const going = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await rename('Sen 2');
    await press('Duplikuj materiał');
    await settle();
    const written = calls.filter((call: Call) => !call.key.startsWith('GET') && !call.key.includes('media'));
    expect(written.map(call => call.key)).toEqual([PUT, 'POST /v1/materials/editorial/versions/v1/duplicate']);
    expect(going).toHaveBeenCalledWith(['/materials', 'c2', 'v9']);
  });

  it('says what is missing before the review and leads there', async () => {
    const { calls, page, press, rename, settle } = await open({}, { title: '', bodyJson: '{"schemaVersion":1,"blocks":[]}', experiences: [], completionPercent: null });
    const gaps = () => [...page.querySelectorAll('#gaps button')].map(one => one.textContent);
    expect(gaps()).toEqual(['Wpisz tytuł', 'Zaznacz, kto to zobaczy', 'Napisz tekst', 'Zaznacz, kiedy materiał jest przeczytany']);
    for (const step of ['Poproś o sprawdzenie', 'Opublikuj']) {
      await press(step);
      expect(TestBed.inject(Ask).question()).toBeNull();
    }
    expect(calls.some(call => call.key.endsWith('/transitions'))).toBe(false);

    document.body.append(page);
    await press('Wpisz tytuł');
    expect(document.activeElement).toBe(page.querySelector('.title textarea'));
    await press('Zaznacz, kiedy materiał jest przeczytany');
    await settle();
    expect(document.activeElement?.id).toBe('completion');
    await rename('Sen');
    expect(gaps()).toHaveLength(3);
  });

  it('publishes a draft at once for someone who may do every step, and says nobody else checked it', async () => {
    const { calls, press, settle } = await open({ 'POST /v1/materials/editorial/versions/v1/transitions': { state: 'x', rowVersion: 'R' } });
    await press('Opublikuj');
    const question = TestBed.inject(Ask).question()!;
    expect(question.title).toBe('Opublikować „Sen”?');
    expect(question.text).toContain('użytkownicy Mental');
    expect(question.text).toContain('Nikt inny tego nie sprawdzał');
    TestBed.inject(Ask).close('');
    await settle();
    expect(calls.filter(call => call.key.endsWith('/transitions')).map(call => call.body.action)).toEqual(['submit', 'approve', 'publish']);
  });

  it('does not send for review what could not be saved', async () => {
    const { calls, press, rename, settle } = await open({ [PUT]: () => refusal(400, { code: 'validation_failed', detail: 'Błąd', errors: [] }) });
    await rename('Sen 2');
    await press('Poproś o sprawdzenie');
    TestBed.inject(Ask).close('');
    await settle();
    expect(calls.some(call => call.key.endsWith('/transitions'))).toBe(false);
  });

  it('shows a published version without a way to change it', async () => {
    const { page, button } = await open({ 'GET /v1/materials/editorial/contents/c1': { id: 'c1', type: 'article', versions: [{ ...SUMMARY, state: 'published' }] } }, { state: 'published' });
    expect(button('Zapisz teraz')).toBeUndefined();
    expect(button('Zmień')).toBeDefined();
    expect(page.querySelector('.title textarea')).toBeNull();
    expect(page.querySelector('.tiptap')!.getAttribute('contenteditable')).toBe('false');
  });

  it('saves on leaving and asks only about what could not be saved', async () => {
    let refused = false;
    const { calls, screen, rename, settle } = await open({ [PUT]: () => (refused ? refusal(409, { code: 'concurrency_conflict', detail: 'Konflikt' }) : { rowVersion: 'R2' }) });
    await rename('Inny');
    expect(await screen.canLeave()).toBe(true);
    expect(calls.filter(call => call.key === PUT)).toHaveLength(1);
    refused = true;
    await rename('Jeszcze inny');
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
    expect(author.button('Odeślij z uwagami')).toBeUndefined();
    expect(author.button('Opublikuj')).toBeUndefined();
    expect(author.button('Usuń materiał')).toBeUndefined();
    TestBed.resetTestingModule();
    const reviewer = await open({}, {}, 'materials.content.read materials.content.review');
    expect(reviewer.button('Poproś o sprawdzenie')).toBeUndefined();
    expect(reviewer.page.querySelector('.title textarea')).toBeNull();
  });

  it('shows what happened to the text, its older versions and what changed since them', async () => {
    const { page, press } = await open({
      [CONTENT]: TWO,
      'GET /v1/materials/editorial/versions/v1/workflow-log': { items: [{ id: 'l1', fromState: 'draft', toState: 'in_review', userId: 'anna', at: '2026-12-01T10:00:00+00:00', comment: 'Sprawdź dawki' }] },
    });
    await press('Historia zmian');
    const history = page.querySelector('app-version-history')!;
    expect(history.textContent).toContain('Sprawdź dawki');
    expect(history.textContent).toContain('Wersja 2, opublikowana');
    expect(history.querySelector('a[aria-label="Porównaj z wersją 2"]')!.getAttribute('href')).toContain('/materials/c1/compare?left=v0&right=v1');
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
      await vi.advanceTimersByTimeAsync(5_000);
      expect(calls.filter(call => call.key === PUT).map(call => call.body.title)).toEqual(['Sen 2']);
      await rename('Sen 23');
      answer({ rowVersion: 'R2' });
      await settle();
      expect(page.querySelector<HTMLTextAreaElement>('.title textarea')!.value).toBe('Sen 23');
      expect(page.textContent).toContain('Niezapisane zmiany');
    } finally {
      vi.useRealTimers();
    }
  });

  it('shows the text as a reader gets it, with nothing to edit', async () => {
    const { page, press } = await open({});
    await press('Podgląd');
    expect(page.querySelector('.opening h1')!.textContent).toBe('Sen');
    expect(page.querySelector('.tiptap')!.getAttribute('contenteditable')).toBe('false');
    await press('Wróć do edycji');
    expect(page.querySelector('.tiptap')!.getAttribute('contenteditable')).toBe('true');
  });
});
