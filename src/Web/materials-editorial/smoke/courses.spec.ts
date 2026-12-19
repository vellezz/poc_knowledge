import { expect, test } from './fixtures';

test('a course gets a lesson and is published once the lesson is', async ({ panel, page, name }) => {
  await panel.open();
  await panel.writeMaterial(name('lekcja'));
  await panel.save();
  const lesson = await panel.hash();

  await panel.frame.getByRole('link', { name: 'Kursy' }).click();
  await panel.create('Nowy kurs', name('kurs'));
  await panel.button('Dodaj moduł').click();
  await panel.frame.getByRole('textbox', { name: 'Tytuł modułu' }).fill('Moduł pierwszy');
  await panel.button('Dodaj lekcję').click();
  const picker = panel.frame.getByRole('dialog');
  await picker.getByRole('searchbox').fill(name('lekcja'));
  await picker.getByRole('button', { name: name('lekcja') }).click();
  await panel.button('Dodaj lekcję').click();
  await picker.getByRole('searchbox').fill(name('lekcja'));
  await expect(picker.getByRole('button', { name: /już w kursie/ })).toBeDisabled();
  await picker.getByRole('button', { name: 'Zamknij' }).click();
  await expect(panel.frame.getByText('PL: Szkic')).toBeVisible();
  await expect(panel.frame.getByText('Lekcje bez opublikowanej wersji: 1 z 1.').first()).toBeVisible();
  await panel.frame.getByRole('checkbox').first().check();
  await panel.tab('Opis kursu').click();
  await panel.text.click();
  await page.keyboard.type('O kursie.');
  await panel.save();
  const course = await panel.hash();

  await panel.act('Wyślij do recenzji');
  await panel.act('Zatwierdź');
  await panel.act('Opublikuj');
  await expect(panel.frame.getByRole('alert')).toBeVisible(); // the lesson is a draft
  await panel.expectState('Zatwierdzona');

  await panel.open(lesson);
  await panel.publish();

  await panel.open(course);
  await expect(panel.frame.getByText('Każda lekcja jest opublikowana.')).toBeVisible();
  await panel.act('Opublikuj');
  await panel.expectState('Opublikowana');
  await panel.button('Nowa wersja').click();
  await panel.expectVersion(2);
  await panel.frame.getByRole('link', { name: name('lekcja') }).click();
  await expect(panel.title).toHaveValue(name('lekcja'));
  await panel.tab('Użycie').click();
  await expect(panel.frame.getByRole('link', { name: `Kurs: ${name('kurs')} (PL)` }).first()).toBeVisible();
});

test('leaving a course with unsaved changes asks first', async ({ panel, name }) => {
  await panel.open('#/courses');
  await panel.create('Nowy kurs', name('wyjście'));
  await panel.frame.getByRole('link', { name: 'Media' }).click();
  await panel.button('Anuluj').click();
  await expect(panel.frame.getByText('Niezapisane zmiany')).toBeVisible();
  await panel.frame.getByRole('link', { name: 'Media' }).click();
  await panel.button('Wyjdź').click();
  await expect(panel.frame.getByRole('heading', { name: 'Media' })).toBeVisible();
});
