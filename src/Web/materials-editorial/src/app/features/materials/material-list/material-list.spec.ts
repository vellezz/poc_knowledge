import { RouterTestingHarness } from '@angular/router/testing';
import { type Call, fakeApi } from '../../../testing/fake-api.fixture';
import { MaterialList } from './material-list';

const LIST = 'GET /v1/materials/editorial/contents';
const version = (id: string, state: string, more: object = {}) => ({ id, language: 'pl', versionNo: 1, state, title: id, experiences: ['mental'], tags: [], ...more });
const material = (id: string, ...versions: object[]) => ({ id, type: 'article', updatedAt: '2026-12-19T10:00:00Z', lastActor: 'anna', versions });

const ROWS = [
  material('c1', version('żywy', 'published'), version('szkic', 'draft', { versionNo: 2 })),
  material('c2', version('do sprawdzenia', 'in_review')),
  material('c3', version('po terminie', 'published', { reviewDueAt: '2020-01-02' })),
  material('c4', version('źródło', 'published'), version('stare', 'published', { language: 'en', isStale: true })),
  material('c5'),
  material('c6', version('gotowe', 'published')),
];
const COUNTS = { all: 40, todo: 5, draft: 1, inReview: 1, approved: 0, published: 4, withdrawn: 0 };

async function open(scopes?: string) {
  const calls = fakeApi(
    {
      // The first page ends with a cursor, the one after it is the last.
      [LIST]: ({ url }: Call) => (url.searchParams.get('cursor') ? { items: [material('c7', version('dalej', 'draft'))] } : { items: ROWS, nextCursor: 'po-c6' }),
      [`${LIST}/counts`]: COUNTS,
    },
    scopes,
  );
  const harness = await RouterTestingHarness.create();
  const settle = async () => {
    for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve)).then(() => harness.fixture.whenStable());
  };
  const show = async () => {
    await harness.navigateByUrl('/materials', MaterialList);
    await settle();
    return harness.routeNativeElement!;
  };
  const asked = (key: string) => calls.filter(call => call.key === key).map(call => call.url.searchParams);
  return { calls, harness, settle, show, lists: () => asked(LIST), counts: () => asked(`${LIST}/counts`) };
}

const press = (page: HTMLElement, words: string) => [...page.querySelectorAll('button')].find(button => button.textContent!.trim().startsWith(words) || button.getAttribute('aria-label')?.startsWith(words))!.click();
const choose = (page: HTMLElement, label: string, value: string) => {
  const box = page.querySelector<HTMLSelectElement>(`select[aria-label="${label}"]`)!;
  box.value = value;
  box.dispatchEvent(new Event('input')); // a browser sends it before `change`
};

describe('list of materials', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('says why a material waits and leads to the version to work on', async () => {
    const { show } = await open();
    const page = await show();
    const rows = [...page.querySelectorAll('.item')].map(row => [row.querySelector('.small')!.textContent, row.querySelector('.button, button')!.textContent, row.querySelector('a')?.getAttribute('href'), row.querySelector('.state')!.textContent, row.querySelector('.due')!.textContent]);
    expect(rows).toEqual([
      ['Masz nieopublikowane zmiany. Czytelnicy widzą poprzednią wersję.', 'Dokończ', '/materials/c1/szkic', 'Zmiany w szkicu', ''],
      ['Czeka na sprawdzenie.', 'Sprawdź', '/materials/c2/do%20sprawdzenia', 'Do sprawdzenia', ''],
      ['Termin przeglądu minął 02.01.2020. Sprawdź, czy treść jest aktualna.', 'Przejrzyj', '/materials/c3/po%20terminie', 'Po terminie przeglądu', '2 sty 2020'],
      ['Wersja po angielsku powstała ze starszego tekstu.', 'Popraw angielską', '/materials/c4/stare', 'Tłumaczenie nieaktualne', ''],
      ['Nie ma jeszcze tekstu.', 'Zacznij pisać', undefined, 'Pusty', ''],
      ['Czytelnicy widzą wersję po polsku.', 'Otwórz', '/materials/c6/gotowe', 'Opublikowane', ''],
    ]);
    expect(page.querySelector('.item .about')!.textContent).toBe('Artykuł, Mental');
    expect(page.querySelector('.item .who')!.textContent!.trim()).toBe('19 gru, anna');
  });

  it('shows the views as tabs with their numbers and asks for the chosen one', async () => {
    const { show, settle, lists } = await open();
    const page = await show();
    expect([...page.querySelectorAll('.tabs button')].map(tab => tab.textContent!.replace(/\s+/g, ' ').trim())).toEqual(['Wszystkie 40', 'Do zrobienia 5', 'Szkice 1', 'Do sprawdzenia 1', 'Sprawdzone 0', 'Opublikowane 4', 'Wycofane 0', 'Kosz']);
    expect(page.querySelector('.paging [role=status]')!.textContent).toBe('1–6 z 40');

    press(page, 'Do zrobienia');
    await settle();
    expect(lists().at(-1)!.get('todo')).toBe('true');
    expect(page.querySelector('.paging [role=status]')!.textContent).toBe('1–6 z 5');
    press(page, 'Opublikowane');
    await settle();
    expect(lists().at(-1)!.get('state')).toBe('published');
    expect(lists().at(-1)!.has('todo')).toBe(false);
    press(page, 'Kosz');
    await settle();
    expect(lists().at(-1)!.get('deleted')).toBe('true');
    expect(lists().at(-1)!.has('state')).toBe(false);
    expect(page.querySelector('.items a')).toBeNull();
  });

  it('narrows the list and its numbers with the same filters and keeps them after coming back', async () => {
    const { harness, settle, show, lists, counts } = await open();
    const page = await show();
    choose(page, 'Wymaga uwagi', 'stale');
    choose(page, 'Rodzaj', 'article');
    await settle();
    for (const asked of [lists().at(-1)!, counts().at(-1)!]) {
      expect(asked.get('stale')).toBe('true');
      expect(asked.get('type')).toBe('article');
    }
    await harness.navigateByUrl('/courses');
    const again = await show();
    expect(lists().at(-1)!.get('stale')).toBe('true');
    expect(again.querySelector<HTMLSelectElement>('select[aria-label="Wymaga uwagi"]')!.value).toBe('stale');

    press(again, 'Wyczyść filtry');
    await settle();
    expect(lists().at(-1)!.has('stale')).toBe(false);
    expect(lists().at(-1)!.has('type')).toBe(false);
  });

  it('sorts by the heading that is pressed and turns the order round when it is pressed again', async () => {
    const { show, settle, lists } = await open();
    const page = await show();
    expect(lists().at(-1)!.get('sort')).toBe('updated');
    press(page, 'Sortuj po tytule');
    await settle();
    expect(lists().at(-1)!.get('sort')).toBe('title');
    expect(page.querySelector('.by[aria-sort]')!.getAttribute('aria-sort')).toBe('ascending');
    press(page, 'Sortuj po tytule');
    await settle();
    expect(lists().at(-1)!.get('sort')).toBe('title_desc');
    press(page, 'Sortuj po terminie przeglądu');
    await settle();
    expect(lists().at(-1)!.get('sort')).toBe('review');
  });

  it('goes to the next page and back, and starts from the first one when the list changes', async () => {
    const { show, settle, lists } = await open();
    const page = await show();
    const button = (words: string) => [...page.querySelectorAll<HTMLButtonElement>('.paging button')].find(one => one.textContent!.includes(words))!;
    expect(button('Poprzednia').disabled).toBe(true);
    expect(lists().at(-1)!.get('limit')).toBe('25');

    button('Następna').click();
    await settle();
    expect(lists().at(-1)!.get('cursor')).toBe('po-c6');
    expect([...page.querySelectorAll('.item .name')].map(name => name.textContent)).toEqual(['dalej']);
    expect(page.querySelector('.paging [role=status]')!.textContent).toBe('26–26 z 40');
    expect(button('Następna').disabled).toBe(true);

    button('Poprzednia').click();
    await settle();
    expect(lists().at(-1)!.has('cursor')).toBe(false);
    expect(page.querySelectorAll('.item')).toHaveLength(6);

    button('Następna').click();
    await settle();
    press(page, 'Sortuj po tytule');
    await settle();
    expect(lists().at(-1)!.has('cursor')).toBe(false);
    expect(button('Poprzednia').disabled).toBe(true);
  });

  it('offers a new material only to those who may write', async () => {
    const reader = await open('materials.content.read');
    const page = await reader.show();
    const buttons = [...page.querySelectorAll('button')].map(button => button.textContent);
    expect(buttons).not.toContain('Nowy materiał');
    expect(buttons).not.toContain('Zacznij pisać');
  });
});
