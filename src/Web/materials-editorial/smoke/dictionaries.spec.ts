import { expect, type Panel, PNG, test } from './fixtures';

async function add(panel: Panel, button: string, name: string) {
  await panel.button(button).click();
  await panel.question.getByRole('textbox').fill(name);
  await panel.answer('Dodaj');
}

test('a topic is named in two languages, used in a material and cannot be deleted until the material is gone', async ({ panel, page, name }) => {
  await panel.open('#/dictionaries');
  await add(panel, 'Dodaj temat', name('temat'));
  await expect(panel.frame.getByText('Zapisano')).toBeVisible();
  const english = panel.frame.getByRole('textbox', { name: `Angielski: ${name('temat')}` });
  await english.fill(name('topic'));
  const saved = page.waitForResponse(response => response.request().method() === 'PUT' && response.url().endsWith('/en'));
  await english.blur();
  expect((await saved).ok()).toBe(true);

  await panel.goTo('Materiały');
  await panel.writeMaterial(name('z tematem'));
  await panel.openMore('Więcej ustawień');
  await panel.frame.getByLabel('Dodaj: Tematy').selectOption({ label: name('temat') });
  await panel.save();

  await panel.open('#/dictionaries/tags');
  const polish = panel.frame.getByRole('textbox', { name: `Polski: ${name('temat')}` });
  await polish.click();
  await panel.button('Usuń nazwę po polsku').click();
  await panel.answer('Usuń');
  await expect(panel.frame.getByRole('alert')).toBeVisible();
  await expect(polish).toBeVisible();
});

test('a person gets a photo, a term an explanation; both are deleted', async ({ panel, name }) => {
  await panel.open('#/dictionaries/persons');
  await add(panel, 'Dodaj osobę', name('osoba'));
  await panel.button('Dodaj zdjęcie').click();
  await panel.frame.locator('app-media-library input[type=file]').setInputFiles({ name: 'osoba.png', mimeType: 'image/png', buffer: PNG });
  await expect(panel.button('Zmień zdjęcie')).toBeVisible();
  await expect(panel.frame.getByText('Zapisano')).toBeVisible();
  const person = panel.frame.getByRole('textbox', { name: `Polski: ${name('osoba')}` });
  await expect(person).toBeVisible();
  await panel.button('Usuń').click();
  await panel.answer('Usuń');
  await expect(person).toHaveCount(0);

  await panel.frame.getByRole('link', { name: 'Pojęcia' }).click();
  await add(panel, 'Dodaj pojęcie', name('pojęcie'));
  await expect(panel.frame.getByRole('alert')).toContainText('Napisz wyjaśnienie');
  await panel.frame.getByRole('link', { name: 'Tematy' }).click();
  await panel.answer('Anuluj');
  await panel.frame.getByLabel('Wyjaśnienie').fill('Opis.');
  await panel.frame.getByLabel('Wyjaśnienie').blur();
  await expect(panel.frame.getByText('Zapisano')).toBeVisible();
  await expect(panel.frame.getByText('Nigdzie.')).toBeVisible();
  await panel.button('Usuń').click();
  await panel.answer('Usuń');
  await expect(panel.frame.getByRole('textbox', { name: `Polski: ${name('pojęcie')}` })).toHaveCount(0);
});
