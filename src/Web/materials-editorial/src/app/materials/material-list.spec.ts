import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { Ask } from '../core/ui';
import { fakeApi } from '../fake-api.fixture';
import { MaterialList } from './material-list';

const LIST = 'GET /v1/materials/editorial/contents';
const version = (id: string, versionNo: number, state: string, reviewDueAt?: string) => ({ id, language: 'pl', versionNo, state, title: 'Sen', experiences: ['mental'], reviewDueAt });

async function open(scopes?: string) {
  const calls = fakeApi(
    {
      [LIST]: { items: [{ id: 'c1', type: 'article', versions: [version('v1', 1, 'published', '2020-01-01T00:00:00+00:00'), version('v2', 2, 'draft')] }] },
      'GET /v1/materials/editorial/contents/counts': { inReview: 2, staleTranslations: 1, reviewOverdue: 3 },
      'DELETE /v1/materials/editorial/contents/c1': new Response(null, { status: 204 }),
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
  const press = async (label: string) => {
    [...harness.routeNativeElement!.querySelectorAll('button')].find(one => one.textContent?.trim() === label)!.click();
    await settle();
  };
  return { calls, harness, settle, show, press, lists: () => calls.filter(call => call.key === LIST).map(call => call.url.search) };
}

describe('list of materials', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('shows what is published next to the newer draft, each with its own link, and an overdue review', async () => {
    const { show } = await open();
    const page = await show();
    const links = [...page.querySelectorAll('app-language-cell a')].map(link => [link.textContent?.trim(), link.getAttribute('href')]);
    expect(links).toEqual([['Opublikowana', '/materials/c1/v1'], ['Szkic', '/materials/c1/v2']]);
    expect(page.querySelector('td.overdue')!.textContent).toBe('2020-01-01');
  });

  it('counts what waits, filters by it and keeps the filter after coming back', async () => {
    const { harness, show, press, lists } = await open();
    const page = await show();
    expect(page.textContent).toContain('W recenzji (2)');
    await press('Nieaktualne tłumaczenia (1)');
    expect(lists().at(-1)).toContain('stale=true');
    await harness.navigateByUrl('/courses');
    const again = await show();
    expect(lists().at(-1)).toContain('stale=true');
    expect(again.querySelector('.chip[aria-pressed=true]')!.textContent).toContain('Nieaktualne tłumaczenia');
  });

  it('deletes a material after a question, only for those who may', async () => {
    const { calls, show, press, settle } = await open();
    await show();
    await press('Usuń');
    expect(TestBed.inject(Ask).question()?.title).toContain('Sen');
    TestBed.inject(Ask).close('');
    await settle();
    expect(calls.some(call => call.key === 'DELETE /v1/materials/editorial/contents/c1')).toBe(true);
    TestBed.resetTestingModule();

    const reader = await open('materials.content.read');
    const page = await reader.show();
    expect(page.querySelector('button.danger')).toBeNull();
    expect([...page.querySelectorAll('button')].some(button => button.textContent === 'Nowy materiał')).toBe(false);
  });
});
