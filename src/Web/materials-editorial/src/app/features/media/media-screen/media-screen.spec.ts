import { getDebugNode } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { Ask } from '../../../core/ask';
import { type Call, fakeApi, refusal } from '../../../testing/fake-api.fixture';
import { MediaScreen } from './media-screen';
import { UploadQueue } from '../upload-queue';

const FILE = { code: 'M1', kind: 'image', contentType: 'image/jpeg', status: 'ready', originalFileName: 'sen.jpg', sizeBytes: 2048, alt: 'Śpiąca osoba', altLanguages: ['pl'], labels: ['sen'], createdAt: '2026-12-01T10:00:00Z' };
const OTHER = { ...FILE, code: 'M2', originalFileName: 'las.jpg', alt: null, altLanguages: [], labels: [] as string[] };
const THIRD = { ...OTHER, code: 'M3', originalFileName: 'morze.jpg' };

async function open(answers: Record<string, unknown> = {}, address = '/media') {
  const details = (file: typeof FILE | typeof OTHER) => ({
    ...file,
    versions: [],
    texts: file.alt ? [{ language: 'pl', alt: file.alt, caption: null, transcript: null, hasSubtitles: false }] : [],
  });
  const calls = fakeApi({
    'GET /v1/media': { items: [FILE, OTHER, THIRD], nextCursor: null },
    'GET /v1/media/counts': { all: 3, undescribed: 2, unused: 1, preparing: 0, expired: 0, bin: 4 },
    'GET /v1/media/labels': [{ name: 'sen', files: 1 }, { name: 'okładka', files: 5 }],
    'GET /v1/media/M1': details(FILE),
    'GET /v1/media/M2': details(OTHER),
    'GET /v1/media/M3': details(THIRD),
    'GET /v1/materials/editorial/where-used': { items: [] },
    'GET /v1/materials/editorial/where-used/media': { items: ['M1'] },
    'GET /v1/materials/editorial/contents': { items: [], nextCursor: null },
    'PUT /v1/media/M1/texts/pl': {},
    ...answers,
  });
  const harness = await RouterTestingHarness.create();
  const screen = await harness.navigateByUrl(address, MediaScreen);
  const page = harness.routeNativeElement!;
  const settle = async () => {
    for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve, 10)).then(() => harness.fixture.whenStable());
  };
  await settle();
  const button = (label: string) => [...page.querySelectorAll('button')].find(one => one.textContent?.trim() === label)!;
  return {
    calls,
    page,
    screen,
    settle,
    button,
    tile: (at: number) => page.querySelectorAll<HTMLButtonElement>('button.tile')[at],
    alt: () => page.querySelector<HTMLTextAreaElement>('app-media-details textarea')!,
    caption: () => page.querySelector<HTMLInputElement>('app-media-details section label input')!,
    press: async (one: HTMLElement) => {
      one.click();
      await settle();
    },
    type: async (field: HTMLInputElement | HTMLTextAreaElement, value: string, leave = true) => {
      field.value = value;
      field.dispatchEvent(new Event('input'));
      if (leave) field.dispatchEvent(new Event('change'));
      await settle();
    },
    written: () => calls.filter(({ key }) => /^(PUT|DELETE)/.test(key)).map(({ key, body }) => [key, body]),
  };
}

describe('media', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('saves a description when the field is left', async () => {
    const { tile, press, type, alt, written, page } = await open();
    await press(tile(0));
    expect(alt().value).toBe('Śpiąca osoba');
    await type(alt(), 'Osoba śpiąca w łóżku');
    expect(written()).toEqual([['PUT /v1/media/M1/texts/pl', { alt: 'Osoba śpiąca w łóżku' }]]);
    expect(page.querySelector('app-media-details [role=status]')!.textContent).toBe('Zapisano');
  });

  it('keeps the texts being typed when the file is read again', async () => {
    const { calls, page, settle, tile, press, type, alt, caption } = await open();
    await press(tile(0));
    await type(caption(), 'Podpis', false);
    const details = getDebugNode(page.querySelector('app-media-details')!)!.componentInstance as { detail: { reload(): void } };
    const before = calls.length;
    details.detail.reload();
    await settle();
    expect(calls.length).toBeGreaterThan(before);
    expect(caption().value).toBe('Podpis');
    expect(alt().value).toBe('Śpiąca osoba');
  });

  it('says that a caption needs a description and asks before it is lost', async () => {
    const { page, screen, settle, tile, press, type, caption, written } = await open();
    await press(tile(1));
    await type(caption(), 'Podpis');
    expect(written()).toEqual([]);
    expect(page.querySelector('app-media-details [role=alert]')!.textContent).toContain('Najpierw napisz, co widać');

    const leaving = screen.canLeave();
    await settle();
    TestBed.inject(Ask).close(null);
    expect(await leaving).toBe(false);
    expect(caption().value).toBe('Podpis');
  });

  it('does not let a used file be deleted and leads to the place that uses it', async () => {
    const { page, button, tile, press } = await open({
      'GET /v1/materials/editorial/where-used': { items: [{ kind: 'version', contentId: 'c1', versionId: 'v1', language: 'pl', title: 'Sen' }] },
    });
    await press(tile(0));
    expect(button('Przenieś do kosza').disabled).toBe(true);
    expect(page.querySelector('app-media-details a')!.getAttribute('href')).toContain('/materials/c1/v1');
  });

  it('shows how many files there are in every view and what each of them lacks', async () => {
    const { page, tile } = await open();
    expect([...page.querySelectorAll('.views .tabs button')].map(view => view.textContent)).toEqual(['Wszystkie 3', 'Bez opisu 2', 'Nieużywane 1', 'W przygotowaniu 0', 'Po terminie praw 0', 'Kosz 4']);
    expect(tile(0).textContent).toContain('W użyciu');
    expect(tile(1).textContent).toContain('Bez opisu');
  });

  it('puts the marked files that nothing uses into the bin, says how many stay and takes them back', async () => {
    const { page, settle, press, button, written, calls } = await open({
      'DELETE /v1/media/M2': {},
      'DELETE /v1/media/M3': () => refusal(409, { detail: 'Plik jest używany.' }),
      'POST /v1/media/bin/M2/restore': {},
    });
    const boxes = page.querySelectorAll<HTMLInputElement>('.slot input');
    boxes[0].click();
    boxes[2].dispatchEvent(new MouseEvent('click', { shiftKey: true, bubbles: true }));
    await settle();
    expect(page.querySelector('.marked')!.textContent).toContain('Zaznaczono: 3');
    await press(button('Do kosza'));
    expect(TestBed.inject(Ask).question()).toBeNull();
    expect(written().map(([key]) => key)).toEqual(['DELETE /v1/media/M2', 'DELETE /v1/media/M3']);
    expect(page.querySelector('.note')!.textContent).toContain('Przeniesiono do kosza: 1. Zostały pliki, które są w użyciu: 2.');
    expect(page.querySelector('.marked')!.textContent).toContain('Zaznaczono: 2');
    await press(button('Cofnij'));
    expect(calls.some(({ key }) => key === 'POST /v1/media/bin/M2/restore')).toBe(true);
    expect(page.querySelector('.note')).toBeNull();
  });

  it('brings files of the bin back and asks before they go for good', async () => {
    const { page, settle, press, button, tile, written, calls } = await open({ 'POST /v1/media/bin/M1/restore': {}, 'DELETE /v1/media/bin/M2': {} });
    await press(button('Kosz 4'));
    expect(calls.at(-1)).toMatchObject({ key: 'POST /v1/media/resolve', body: { withBin: true } });
    await press(tile(0));
    expect(page.querySelector('app-media-details')).toBeNull();
    await press(button('Przywróć'));
    expect(calls.some(({ key }) => key === 'POST /v1/media/bin/M1/restore')).toBe(true);
    await press(tile(1));
    await press(button('Usuń na zawsze'));
    const ask = TestBed.inject(Ask);
    expect(ask.question()?.title).toBe('Usunąć plik na zawsze?');
    ask.close('');
    await settle();
    expect(written().map(([key]) => key)).toEqual(['DELETE /v1/media/bin/M2']);
  });

  it('keeps the labels and the rights of a file as they are typed', async () => {
    const { page, calls, tile, press, type } = await open({ 'POST /v1/media/labels': {}, 'PUT /v1/media/M1/rights': {} });
    await press(tile(0));
    const field = (label: string) => [...page.querySelectorAll<HTMLLabelElement>('app-media-details label')].find(one => one.textContent!.startsWith(label))!.querySelector('input')!;
    expect(field('Etykiety pliku').value).toBe('sen');
    await type(field('Etykiety pliku'), 'Lato 2026,  okładka');
    expect(calls.find(({ key }) => key === 'POST /v1/media/labels')!.body).toEqual({ codes: ['M1'], add: ['lato 2026', 'okładka'], remove: ['sen'] });
    await type(field('Autor'), ' Anna Nowak ');
    await type(field('Wolno pokazywać do'), '2027-01-31');
    expect(calls.filter(({ key }) => key === 'PUT /v1/media/M1/rights').at(-1)!.body).toEqual({ author: 'Anna Nowak', source: null, license: null, rightsExpireOn: '2027-01-31' });
  });

  it('gives labels and rights to all the marked files, changing only what was typed', async () => {
    const { page, calls, settle, press, button, type } = await open({
      'GET /v1/media/M2': { ...OTHER, versions: [], texts: [], author: 'Jan', license: 'CC BY' },
      'POST /v1/media/labels': {},
      'PUT /v1/media/M2/rights': {},
      'PUT /v1/media/M3/rights': {},
    });
    const boxes = page.querySelectorAll<HTMLInputElement>('.slot input');
    boxes[1].click();
    boxes[2].click();
    await settle();
    await press(button('Etykiety i prawa'));
    const field = (label: string) => [...page.querySelectorAll<HTMLLabelElement>('app-media-bulk label')].find(one => one.textContent!.startsWith(label))!.querySelector('input')!;
    await type(field('Dodaj etykiety'), 'okładka');
    await type(field('Licencja'), 'CC0');
    await press(button('Zmień w zaznaczonych'));
    expect(calls.find(({ key }) => key === 'POST /v1/media/labels')!.body).toEqual({ codes: ['M2', 'M3'], add: ['okładka'], remove: [] });
    expect(calls.find(({ key }) => key === 'PUT /v1/media/M2/rights')!.body).toMatchObject({ author: 'Jan', license: 'CC0' });
    expect(page.querySelector('app-media-bulk [role=status]')!.textContent).toBe('Zmieniono pliki: 2');
  });

  it('leads through the images just added, one after another', async () => {
    const { page, alt, button, press } = await open({}, '/media?describe=M2,M3');
    expect(alt().value).toBe('');
    await press(button('Następny obraz (zostało 1)'));
    expect(page.querySelector<HTMLInputElement>('app-media-details label input')!.value).toBe('morze.jpg');
    expect(button('To już ostatni obraz').disabled).toBe(true);
  });

  it('refuses a file of another kind in place of this one', async () => {
    const { page, tile, press, settle } = await open();
    await press(tile(0));
    const field = page.querySelector<HTMLInputElement>('app-media-details input[type=file]')!;
    Object.defineProperty(field, 'files', { value: [new File(['x'], 'nagranie.mp3')] });
    field.dispatchEvent(new Event('change'));
    await settle();
    expect(page.querySelector('app-media-details')!.textContent).toContain('Wybierz plik tego samego rodzaju.');
  });
});

describe('files being added', () => {
  afterEach(() => vi.unstubAllGlobals());
  const states = (queue: UploadQueue) => queue.uploads().map(({ state, why }) => why || state);
  const settle = () => new Promise(resolve => setTimeout(resolve, 20));

  it('refuses what the service would not take, without sending it', async () => {
    const calls = fakeApi({});
    const queue = TestBed.inject(UploadQueue);
    const large = new File(['x'], 'duzy.PNG');
    Object.defineProperty(large, 'size', { value: 21 * 1024 * 1024 });
    queue.add([new File(['x'], 'program.exe'), large]);
    await settle();
    expect(states(queue)).toEqual(['Tego rodzaju pliku nie można dodać.', 'Plik jest za duży. Największy może mieć 20 MB.']);
    expect(calls).toEqual([]);
  });

  it('asks about a file that is already there', async () => {
    const calls = fakeApi({ 'GET /v1/media': ({ url }: Call) => ({ items: url.searchParams.get('sizeBytes') === '3' ? [FILE] : [], nextCursor: null }) });
    const queue = TestBed.inject(UploadQueue);
    queue.add([new File(['abc'], 'sen.jpg')]);
    await settle();
    expect(queue.uploads()[0]).toMatchObject({ state: 'same', code: 'M1' });
    expect(calls.map(({ url }) => url.searchParams.get('kind'))).toEqual(['image']);
    queue.drop(queue.uploads()[0].id);
    expect(queue.uploads()).toEqual([]);
  });
});
