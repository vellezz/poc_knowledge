import { RouterTestingHarness } from '@angular/router/testing';
import { fakeApi } from '../fake-api.fixture';
import { MediaScreen } from './media-screen';

const FILE = { code: 'M1', kind: 'image', status: 'ready', originalFileName: 'sen.jpg', sizeBytes: 2048 };

async function open(uses: unknown[]) {
  const calls = fakeApi({
    'GET /v1/media': { items: [FILE], nextCursor: null },
    'GET /v1/media/M1': { ...FILE, texts: [{ language: 'pl', alt: 'Śpiąca osoba', caption: null, transcript: null, hasSubtitles: false }] },
    'GET /v1/materials/editorial/where-used': { items: uses },
    'PUT /v1/media/M1/texts/pl': {},
  });
  const harness = await RouterTestingHarness.create();
  await harness.navigateByUrl('/media', MediaScreen);
  const page = harness.routeNativeElement!;
  const settle = async () => {
    for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve, 10)).then(() => harness.fixture.whenStable());
  };
  await settle();
  page.querySelector<HTMLButtonElement>('button.tile')!.click();
  await settle();
  const button = (label: string) => [...page.querySelectorAll('button')].find(one => one.textContent?.trim() === label)!;
  return { calls, page, settle, button };
}

describe('media', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('saves the texts of the chosen language', async () => {
    const { calls, page, settle, button } = await open([]);
    const alt = page.querySelector<HTMLInputElement>('app-media-details form input')!;
    expect(alt.value).toBe('Śpiąca osoba');
    alt.value = 'Osoba śpiąca w łóżku';
    alt.dispatchEvent(new Event('input'));
    await settle();
    button('Zapisz teksty').click();
    await settle();
    expect(calls.find(call => call.key.startsWith('PUT'))?.body).toEqual({ alt: 'Osoba śpiąca w łóżku' });
  });

  it('does not let a used file be deleted and leads to the place that uses it', async () => {
    const { page, button } = await open([{ kind: 'version', contentId: 'c1', versionId: 'v1', language: 'pl', title: 'Sen' }]);
    expect(button('Usuń plik').disabled).toBe(true);
    expect(page.querySelector('app-media-details a')!.getAttribute('href')).toContain('/materials/c1/v1');
  });

  it('lets an unused file be deleted', async () => {
    const { button } = await open([]);
    expect(button('Usuń plik').disabled).toBe(false);
  });
});
