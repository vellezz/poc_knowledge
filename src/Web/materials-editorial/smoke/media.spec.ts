import { expect, type Panel, PNG, test, WAV } from './fixtures';

async function upload(panel: Panel, name: string, mimeType: string, buffer: Buffer) {
  await panel.frame.locator('input[type=file]').first().setInputFiles({ name, mimeType, buffer });
  await expect(panel.frame.locator('app-media-details').getByRole('heading', { name })).toBeVisible();
}

async function saveTexts(panel: Panel) {
  // The button is off also while saving, so the answer is what tells that the texts are stored.
  const saved = panel.page.waitForResponse(response => response.request().method() === 'PUT' && response.url().includes('/texts/'));
  await panel.button('Zapisz teksty').click();
  expect((await saved).ok()).toBe(true);
  await expect(panel.button('Zapisz teksty')).toBeDisabled();
}

const fileName = (text: string, extension: string) => `${text.toLowerCase().replace(/[^a-z0-9]+/g, '-')}.${extension}`;

test('a picture gets texts per language, is found by name and deleted', async ({ panel, name }) => {
  const file = fileName(name('obraz'), 'png');
  await panel.open('#/media');
  await upload(panel, file, 'image/png', PNG);
  await panel.frame.getByLabel('Tekst alternatywny').fill('Czerwony kwadrat');
  await panel.frame.getByLabel('Podpis').fill('Podpis');
  await saveTexts(panel);

  await panel.open('#/media');
  await panel.frame.getByRole('searchbox').fill(file);
  await panel.frame.getByRole('button', { name: file }).click();
  await expect(panel.frame.getByLabel('Tekst alternatywny')).toHaveValue('Czerwony kwadrat');
  await panel.button('English').click();
  await expect(panel.frame.getByLabel('Tekst alternatywny')).toHaveValue('');

  await panel.button('Usuń plik').click();
  await panel.button('Usuń').click();
  await expect(panel.frame.getByText('Brak plików.')).toBeVisible();
});

test('a recording gets a transcript and subtitles, which can be taken away', async ({ panel, name }) => {
  await panel.open('#/media');
  await upload(panel, fileName(name('nagranie'), 'wav'), 'audio/wav', WAV);
  await panel.frame.getByLabel('Transkrypcja').fill('Cisza.');
  await saveTexts(panel);

  const vtt = Buffer.from('WEBVTT\n\n00:00.000 --> 00:00.100\nCisza\n');
  await panel.frame.locator('app-media-details input[type=file]').setInputFiles({ name: 'pl.vtt', mimeType: 'text/vtt', buffer: vtt });
  await expect(panel.frame.getByText('Napisy (WebVTT): dodane')).toBeVisible();
  await expect(panel.frame.getByLabel('Transkrypcja')).toHaveValue('Cisza.');
  await panel.button('Usuń napisy').click();
  await expect(panel.frame.getByText('Napisy (WebVTT): brak')).toBeVisible();
});

test('a file used in a material cannot be deleted and leads to that material', async ({ panel, name }) => {
  const file = fileName(name('uzyty'), 'png');
  await panel.open('#/media');
  await upload(panel, file, 'image/png', PNG);
  await panel.frame.getByRole('link', { name: 'Materiały' }).click();
  await panel.writeMaterial(name('z obrazem'));
  await panel.text.click();
  await panel.button('+ Wstaw').click();
  await panel.button('Obraz').click();
  const picker = panel.frame.getByRole('dialog');
  await picker.getByRole('searchbox').fill(file);
  await picker.getByRole('button', { name: file }).click();
  await panel.frame.getByLabel('Tekst alternatywny (wymagany)').fill('Czerwony kwadrat');
  await panel.save();

  await panel.open('#/media');
  await panel.frame.getByRole('searchbox').fill(file);
  await panel.frame.getByRole('button', { name: file }).click();
  const use = panel.frame.locator('app-media-details').getByRole('link', { name: name('z obrazem') });
  await expect(use).toBeVisible();
  await expect(panel.button('Usuń plik')).toBeDisabled();
  await use.click();
  await expect(panel.title).toHaveValue(name('z obrazem'));
});
