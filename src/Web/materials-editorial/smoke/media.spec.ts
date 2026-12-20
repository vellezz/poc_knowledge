import { expect, type Panel, picture, PNG, test, unique, WAV } from './fixtures';

const fileName = (text: string, extension: string) => `${text.toLowerCase().replace(/[^a-z0-9]+/g, '-')}.${extension}`;

/** Adds a file and opens it. */
async function add(panel: Panel, name: string, mimeType: string, buffer: Buffer) {
  await panel.frame.getByLabel('Nowe pliki').setInputFiles({ name, mimeType, buffer });
  await panel.button(`Pokaż: ${name}`).click();
  await expect(panel.frame.getByLabel('Nazwa pliku')).toHaveValue(name);
  await panel.frame.locator('app-upload-panel').getByRole('button', { name: 'Zamknij' }).click();
}

/** Types into a field and leaves it, which saves it. */
async function fill(panel: Panel, label: string, text: string) {
  const saved = panel.page.waitForResponse(response => response.request().method() === 'PUT' && response.url().includes('/v1/media/'));
  await panel.frame.getByLabel(label).fill(text);
  await panel.frame.getByLabel(label).blur();
  expect((await saved).ok()).toBe(true);
}

const find = (panel: Panel, text: string) => panel.frame.getByRole('searchbox', { name: 'Szukaj pliku' }).fill(text);
const tile = (panel: Panel, name: string) => panel.frame.locator('button.tile', { hasText: name });

test('a picture is described, found by its description, shown large and deleted', async ({ panel, page, name }) => {
  const file = fileName(name('obraz'), 'png');
  await panel.open('#/media');
  await add(panel, file, 'image/png', unique(PNG));
  await fill(panel, 'Co widać na obrazie', name('Żółty kwadrat'));
  await fill(panel, 'Podpis pod obrazem', 'Podpis');

  await panel.open('#/media');
  await find(panel, name('zolty kwadrat'));
  await tile(panel, file).click();
  await expect(panel.frame.getByLabel('Podpis pod obrazem')).toHaveValue('Podpis');
  await panel.button('Pokaż duży podgląd').click();
  await expect(panel.frame.getByRole('dialog', { name: 'Duży podgląd' })).toContainText(name('Żółty kwadrat'));
  await page.keyboard.press('Escape');
  await panel.button('Angielski').click();
  await expect(panel.frame.getByLabel('Co widać na obrazie')).toHaveValue('');

  await panel.button('Przenieś do kosza').click();
  await expect(panel.frame.getByText('Przeniesiono do kosza: 1.')).toBeVisible();
  await expect(panel.frame.getByText('Nic nie pasuje do wybranych filtrów.')).toBeVisible();
  await panel.button('Cofnij').click();
  await expect(tile(panel, file)).toBeVisible();

  await tile(panel, file).click();
  await panel.button('Przenieś do kosza').click();
  await panel.frame.getByRole('group', { name: 'Pokaż' }).getByRole('button', { name: /^Kosz/ }).click();
  await tile(panel, file).click();
  await panel.button('Usuń na zawsze').click();
  await panel.answer('Usuń na zawsze');
  await expect(panel.frame.getByText('Kosz jest pusty.')).toBeVisible();
});

test('a picture gets labels and rights, a point of its frame, is cropped and comes back as it was', async ({ panel, name }) => {
  const file = fileName(name('kadr'), 'png');
  const label = name('etykieta').toLowerCase();
  const answered = (method: string, part: string) => panel.page.waitForResponse(response => response.request().method() === method && response.url().includes(part));
  await panel.open('#/media');
  await add(panel, file, 'image/png', picture(40, 30));

  const labelled = answered('POST', '/v1/media/labels');
  await panel.frame.getByLabel('Etykiety pliku').fill(label);
  await panel.frame.getByLabel('Etykiety pliku').blur();
  expect((await labelled).ok()).toBe(true);
  await fill(panel, 'Autor', 'Anna Nowak');
  await fill(panel, 'Wolno pokazywać do', '2020-01-31');
  await expect(panel.frame.getByText('Prawa do tego pliku wygasły 31 stycznia 2020.')).toBeVisible();

  await panel.button('Ustaw punkt kadru').click();
  const pointed = answered('PUT', '/focal-point');
  await panel.frame.locator('.big img').click({ position: { x: 2, y: 2 } });
  expect((await pointed).ok()).toBe(true);
  await expect(panel.frame.locator('.big .focal')).toBeVisible();

  await panel.button('Przytnij').click();
  const box = panel.frame.locator('app-image-crop .box');
  await box.focus();
  for (let step = 0; step < 10; step++) await box.press('Shift+ArrowLeft');
  await expect(panel.frame.locator('app-image-crop .size')).toHaveText('32 × 30 px');
  const cropped = answered('PUT', '/file');
  await panel.button('Zapisz przycięty obraz').click();
  expect((await cropped).ok()).toBe(true);
  await expect(panel.frame.locator('app-media-details')).toContainText('32 × 30');
  await expect(panel.frame.locator('.big .focal')).toHaveCount(0);

  await panel.frame.locator('.versions').getByRole('button', { name: /^Przywróć wersję/ }).click();
  await expect(panel.frame.locator('app-media-details')).toContainText('40 × 30');

  await panel.frame.locator('app-media-details').getByRole('button', { name: 'Zamknij' }).click();
  await panel.frame.getByLabel('Etykieta').selectOption(label);
  await expect(panel.frame.locator('button.tile')).toHaveCount(1);
  await expect(tile(panel, file)).toContainText('Prawa wygasły');
  await panel.frame.getByRole('group', { name: 'Pokaż' }).getByRole('button', { name: /^Po terminie praw/ }).click();
  await expect(tile(panel, file)).toBeVisible();
});

test('several pictures are added at once, described one after another and deleted together', async ({ panel, name }) => {
  const files = ['a', 'b'].map(letter => ({ name: fileName(name(`seria ${letter}`), 'png'), mimeType: 'image/png', buffer: unique(PNG) }));
  await panel.open('#/media');
  await panel.frame.getByLabel('Nowe pliki').setInputFiles([...files, { name: 'program.exe', mimeType: 'application/octet-stream', buffer: PNG }]);
  await expect(panel.frame.getByText('Tego rodzaju pliku nie można dodać.')).toBeVisible();
  await panel.button('Opisz dodane obrazy (2)').click();
  await fill(panel, 'Co widać na obrazie', 'Pierwszy');
  await panel.button('Następny obraz (zostało 1)').click();
  await expect(panel.frame.getByLabel('Co widać na obrazie')).toHaveValue('');
  await fill(panel, 'Co widać na obrazie', 'Drugi');
  await panel.frame.locator('app-media-details').getByRole('button', { name: 'Zamknij' }).click();

  await panel.frame.getByLabel('Nowe pliki').setInputFiles(files[0]);
  await expect(panel.frame.getByText('Taki plik już tu jest.')).toBeVisible();
  await panel.button('Pokaż go').click();
  await expect(panel.frame.getByLabel('Nazwa pliku')).toHaveValue(files[0].name);

  await find(panel, fileName(name('seria'), '').slice(0, -1));
  await expect(panel.frame.locator('button.tile')).toHaveCount(2);
  for (const file of files) await panel.frame.getByRole('checkbox', { name: `Zaznacz: ${file.name}` }).check();
  await panel.button('Etykiety i prawa').click();
  await expect(panel.frame.getByRole('heading', { name: 'Zaznaczone pliki: 2' })).toBeVisible();
  await panel.frame.getByLabel('Licencja').fill('CC0');
  await panel.button('Zmień w zaznaczonych').click();
  await expect(panel.frame.getByText('Zmieniono pliki: 2')).toBeVisible();
  await panel.frame.locator('.marked').getByRole('button', { name: 'Do kosza' }).click();
  await expect(panel.frame.locator('button.tile')).toHaveCount(0);
  await expect(panel.frame.getByText('Przeniesiono do kosza: 2.')).toBeVisible();
});

test('a recording gets a transcript and subtitles, which can be taken away', async ({ panel, name }) => {
  await panel.open('#/media');
  await add(panel, fileName(name('nagranie'), 'wav'), 'audio/wav', unique(WAV));
  await fill(panel, 'Zapis nagrania', 'Cisza.');

  const vtt = Buffer.from('WEBVTT\n\n00:00.000 --> 00:00.100\nCisza\n');
  await panel.frame.getByLabel('Plik z napisami').setInputFiles({ name: 'pl.vtt', mimeType: 'text/vtt', buffer: vtt });
  await expect(panel.frame.getByText('Napisy: dodane')).toBeVisible();
  await expect(panel.frame.getByLabel('Zapis nagrania')).toHaveValue('Cisza.');
  await panel.button('Usuń napisy').click();
  await expect(panel.frame.getByText('Napisy: brak')).toBeVisible();
});

test('a file used in a material cannot be deleted, only replaced, and leads to that material', async ({ panel, name }) => {
  const file = fileName(name('uzyty'), 'png');
  await panel.open('#/media');
  await add(panel, file, 'image/png', unique(PNG));
  await fill(panel, 'Co widać na obrazie', 'Czerwony kwadrat');
  await panel.goTo('Materiały');
  await panel.writeMaterial(name('z obrazem'));
  await panel.insert('Obraz');
  await panel.frame.getByRole('searchbox', { name: 'Szukaj pliku' }).fill(file);
  await tile(panel, file).click();
  await expect(panel.frame.getByLabel('Co widać na obrazie')).toHaveValue('Czerwony kwadrat');
  await panel.save();

  await panel.open('#/media');
  await find(panel, file);
  await expect(tile(panel, file)).toContainText('W użyciu');
  await tile(panel, file).click();
  const use = panel.frame.locator('app-media-details').getByRole('link', { name: name('z obrazem') });
  await expect(use).toBeVisible();
  await expect(panel.button('Przenieś do kosza')).toBeDisabled();

  const before = await panel.frame.locator('.big img').getAttribute('src');
  await panel.frame.getByLabel('Nowy plik').setInputFiles({ name: 'nowy.png', mimeType: 'image/png', buffer: unique(PNG) });
  await expect(panel.frame.getByRole('dialog', { name: 'Zastąpić plik?' })).toContainText('liczba miejsc: 1');
  await panel.button('Zastąp').click();
  await expect(panel.frame.locator('.big img')).not.toHaveAttribute('src', before!);
  await expect(panel.frame.getByLabel('Co widać na obrazie')).toHaveValue('Czerwony kwadrat');

  await use.click();
  await expect(panel.title).toHaveValue(name('z obrazem'));
  await expect.poll(() => panel.text.locator('img').evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
});
