import { expect, PNG, test } from './fixtures';

test('a tag is added in two languages, used in a material and cannot be deleted until the material is gone', async ({ panel, name }) => {
  const code = name('tag').toLowerCase().replace(/[^a-z0-9]+/g, '-');
  await panel.open('#/dictionaries');
  await panel.button('Dodaj tag').click();
  await panel.frame.getByLabel('Kod', { exact: false }).fill(code);
  await panel.frame.getByLabel('Nazwa').fill(name('etykieta'));
  await panel.button('Zapisz').click();
  const row = panel.frame.getByRole('row').filter({ hasText: code });
  await expect(row).toContainText(name('etykieta'));
  await panel.button('English').click();
  await panel.frame.getByLabel('Nazwa').fill(name('label'));
  await panel.button('Zapisz').click();
  await expect(row).toContainText(name('label'));

  await panel.frame.getByRole('link', { name: 'Materiały' }).click();
  await panel.writeMaterial(name('z tagiem'));
  await panel.tab('Materiał').click();
  await panel.frame.getByLabel('Dodaj: Tagi').selectOption({ label: name('etykieta') });
  await panel.save();

  await panel.open('#/dictionaries/tags');
  await panel.button(code).click();
  await panel.button('Usuń w tym języku').click();
  await panel.answer('Usuń');
  await expect(panel.frame.getByRole('alert')).toBeVisible();
  await expect(row).toContainText(name('etykieta'));
});

test('a person gets a photo, a term a definition; both are deleted', async ({ panel, name }) => {
  const code = name('wpis').toLowerCase().replace(/[^a-z0-9]+/g, '-');
  await panel.open('#/dictionaries/persons');
  await panel.button('Dodaj osobę').click();
  await panel.frame.getByLabel('Kod', { exact: false }).fill(code);
  await panel.frame.getByLabel('Imię i nazwisko').fill(name('osoba'));
  await panel.button('Wybierz zdjęcie').click();
  const picker = panel.frame.getByRole('dialog');
  await picker.locator('input[type=file]').setInputFiles({ name: `${code}.png`, mimeType: 'image/png', buffer: PNG });
  await expect(panel.button('Zmień zdjęcie')).toBeVisible();
  await panel.button('Zapisz').click();
  await expect(panel.button('Zapisz')).toBeDisabled();
  await expect(panel.frame.getByRole('row').filter({ hasText: code })).toBeVisible();
  await panel.button('Usuń w tym języku').click();
  await panel.answer('Usuń');
  await expect(panel.frame.getByRole('row').filter({ hasText: code })).toHaveCount(0);

  await panel.frame.getByRole('link', { name: 'Pojęcia' }).click();
  await panel.button('Dodaj pojęcie').click();
  await panel.frame.getByLabel('Kod', { exact: false }).fill(code);
  await panel.frame.getByLabel('Nazwa').fill(name('pojęcie'));
  await panel.frame.getByRole('link', { name: 'Tagi' }).click();
  await panel.answer('Anuluj');
  await panel.frame.getByLabel('Definicja').fill('Opis.');
  await panel.button('Zapisz').click();
  await expect(panel.frame.getByText('Pojęcia nie używa żadna wersja.')).toBeVisible();
  await panel.button('Usuń w tym języku').click();
  await panel.answer('Usuń');
  await expect(panel.frame.getByRole('row').filter({ hasText: code })).toHaveCount(0);
});
