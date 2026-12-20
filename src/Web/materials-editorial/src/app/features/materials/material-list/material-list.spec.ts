import { RouterTestingHarness } from '@angular/router/testing';
import { type Call, fakeApi } from '../../../testing/fake-api.fixture';
import { MaterialList } from './material-list';

const LIST = 'GET /v1/materials/editorial/contents';
const version = (id: string, state: string, more: object = {}) => ({ id, language: 'pl', versionNo: 1, state, title: id, experiences: ['mental'], tags: [], ...more });
const material = (id: string, ...versions: object[]) => ({ id, type: 'article', updatedAt: '2026-12-19T10:00:00Z', lastActor: 'anna', versions });

const TODO = [
  material('c1', version('żywy', 'published'), version('szkic', 'draft', { versionNo: 2 })),
  material('c2', version('do sprawdzenia', 'in_review')),
  material('c3', version('po terminie', 'published', { reviewDueAt: '2020-01-02' })),
  material('c4', version('źródło', 'published'), version('stare', 'published', { language: 'en', isStale: true })),
  material('c5'),
];

async function open(scopes?: string) {
  const calls = fakeApi({ [LIST]: ({ url }: Call) => ({ items: url.searchParams.get('todo') === 'true' ? TODO : [material('c6', version('gotowe', 'published'))] }) }, scopes);
  const harness = await RouterTestingHarness.create();
  const settle = async () => {
    for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve)).then(() => harness.fixture.whenStable());
  };
  const show = async () => {
    await harness.navigateByUrl('/materials', MaterialList);
    await settle();
    return harness.routeNativeElement!;
  };
  return { calls, harness, settle, show, lists: () => calls.filter(call => call.key === LIST).map(call => call.url.search) };
}

describe('list of materials', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('says why a material waits and leads to the version to work on', async () => {
    const { show } = await open();
    const page = await show();
    const rows = [...page.querySelectorAll('.item')].map(row => [row.querySelector('.small')!.textContent, row.querySelector('.button, button')!.textContent, row.querySelector('a')?.getAttribute('href'), row.querySelector('.badge')!.textContent + ' | ' + row.querySelector('.about')!.textContent + ' | ' + row.querySelector('.who')!.textContent!.trim()]);
    expect(rows).toEqual([
      ['Masz nieopublikowane zmiany. Czytelnicy widzą poprzednią wersję.', 'Dokończ', '/materials/c1/szkic', 'Zmiany w szkicu | Artykuł, Mental | 19 gru, anna'],
      ['Czeka na sprawdzenie.', 'Sprawdź', '/materials/c2/do%20sprawdzenia', 'Do sprawdzenia | Artykuł, Mental | 19 gru, anna'],
      ['Termin przeglądu minął 02.01.2020. Sprawdź, czy treść jest aktualna.', 'Przejrzyj', '/materials/c3/po%20terminie', 'Po terminie przeglądu | Artykuł, Mental | 19 gru, anna'],
      ['Wersja po angielsku powstała ze starszego tekstu.', 'Popraw angielską', '/materials/c4/stare', 'Tłumaczenie nieaktualne | Artykuł, Mental | 19 gru, anna'],
      ['Nie ma jeszcze tekstu.', 'Zacznij pisać', undefined, 'Pusty | Artykuł | 19 gru, anna'],
      ['Czytelnicy widzą wersję po polsku.', 'Otwórz', '/materials/c6/gotowe', 'Opublikowane | Artykuł, Mental | 19 gru, anna'],
    ]);
    expect([...page.querySelectorAll('h2.group')].map(one => one.textContent)).toEqual(['Do zrobienia', 'Opublikowane']);
  });

  it('keeps the filter after coming back', async () => {
    const { harness, settle, show, lists } = await open();
    const page = await show();
    const box = page.querySelector<HTMLSelectElement>('.head select')!;
    box.value = 'stale=true';
    box.dispatchEvent(new Event('input')); // a browser sends it before `change`
    await settle();
    expect(lists().slice(-2).every(search => search.includes('stale=true'))).toBe(true);
    await harness.navigateByUrl('/courses');
    const again = await show();
    expect(lists().at(-1)).toContain('stale=true');
    expect(again.querySelector<HTMLSelectElement>('.head select')!.value).toBe('stale=true');
  });

  it('offers a new material only to those who may write', async () => {
    const reader = await open('materials.content.read');
    const page = await reader.show();
    const buttons = [...page.querySelectorAll('button')].map(button => button.textContent);
    expect(buttons).not.toContain('Nowy materiał');
    expect(buttons).not.toContain('Zacznij pisać');
  });
});
