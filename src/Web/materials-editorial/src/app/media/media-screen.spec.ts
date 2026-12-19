import { getDebugNode } from '@angular/core';
import { RouterTestingHarness } from '@angular/router/testing';
import { fakeApi } from '../fake-api.fixture';
import { MediaScreen } from './media-screen';

const FILE = { code: 'M1', kind: 'image', status: 'ready', originalFileName: 'sen.jpg', sizeBytes: 2048 };

async function open(uses: unknown[], alt: string | null = 'Śpiąca osoba') {
  const calls = fakeApi({
    'GET /v1/media': { items: [FILE], nextCursor: null },
    'GET /v1/media/M1': { ...FILE, texts: [{ language: 'pl', alt, caption: null, transcript: null, hasSubtitles: false }] },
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

  it('keeps the texts being typed when the file is read again', async () => {
    const { calls, page, settle, button } = await open([]);
    const [alt, caption] = [...page.querySelectorAll<HTMLInputElement>('app-media-details form input')];
    caption.value = 'Podpis';
    caption.dispatchEvent(new Event('input'));
    const details = getDebugNode(page.querySelector('app-media-details')!)!.componentInstance as { detail: { reload(): void } };
    const before = calls.length;
    details.detail.reload();
    await settle();
    expect(calls.length).toBeGreaterThan(before);
    expect(caption.value).toBe('Podpis');
    expect(alt.value).toBe('Śpiąca osoba');
    expect(button('Zapisz teksty').disabled).toBe(false);
  });

  it('does not carry unsaved texts over to another language', async () => {
    const { page, settle, button } = await open([], null);
    const caption = () => page.querySelectorAll<HTMLInputElement>('app-media-details form input')[1];
    button('angielski').click();
    await settle();
    caption().value = 'Caption';
    caption().dispatchEvent(new Event('input'));
    await settle();
    button('polski').click();
    await settle();
    button('angielski').click();
    await settle();
    expect(caption().value).toBe('');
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
