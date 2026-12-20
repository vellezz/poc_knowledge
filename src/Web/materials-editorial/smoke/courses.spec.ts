import { expect, test } from './fixtures';

test('a course gets a lesson from the library and is published once the lesson is', async ({ panel, page, name }) => {
  await panel.open();
  await panel.writeMaterial(name('lekcja'));
  await panel.save();
  const lesson = await panel.hash();

  await panel.open('#/courses');
  await panel.create('Nowy kurs', name('kurs'));
  await panel.text.click();
  await page.keyboard.type('O kursie.');
  await panel.frame.getByRole('checkbox', { name: 'Użytkownicy Mental' }).check();
  await panel.button('Dodaj moduł').click();
  await panel.frame.getByRole('textbox', { name: 'Tytuł modułu' }).fill('Moduł pierwszy');
  await panel.button('Dodaj lekcje').click();
  await panel.searchUntil(panel.frame.getByRole('searchbox', { name: 'Szukaj materiału' }), name('lekcja'), () => panel.button(`Dodaj: ${name('lekcja')}`).click({ timeout: 2000 }));
  const program = panel.frame.locator('app-course-program');
  await expect(program.getByRole('link', { name: name('lekcja') })).toBeVisible();
  await expect(program.getByText('Szkic')).toBeVisible();
  await expect(panel.frame.locator('app-material-library').getByRole('button', { name: `Usuń z kursu: ${name('lekcja')}` })).toBeVisible();
  await panel.button('Gotowe').click();
  await panel.save();
  const course = await panel.hash();

  await panel.inBar('Opublikuj').click(); // the lesson is a draft
  await expect(panel.question).toHaveCount(0);
  await expect(panel.frame.locator('#gaps:not(.ready)')).toBeVisible();
  await panel.expectState('Szkic');

  await panel.open(lesson);
  await panel.publish();

  await panel.open(course);
  await expect(panel.frame.locator('#gaps.ready')).toBeVisible();
  await panel.publish();
  await panel.button('Zmień').click();
  await panel.expectState('Szkic');
  await program.getByRole('link', { name: name('lekcja') }).click();
  await expect(panel.frame.getByRole('heading', { name: name('lekcja') })).toBeVisible();
  await panel.openMore('Gdzie jest użyty');
  await expect(panel.frame.locator('app-usages').getByRole('link', { name: name('kurs') }).first()).toBeVisible();
});

test('lessons are put in order by dragging and with arrow keys', async ({ panel, name }) => {
  const [one, other] = [name('raz'), name('dwa')];
  for (const title of [one, other]) {
    await panel.open();
    await panel.create('Nowy materiał', title);
    await panel.save();
  }
  await panel.open('#/courses');
  await panel.create('Nowy kurs', name('kolejność'));
  for (const title of ['Pierwszy', 'Drugi']) {
    await panel.button('Dodaj moduł').click();
    await panel.frame.getByRole('textbox', { name: 'Tytuł modułu' }).last().fill(title);
  }
  await panel.button('Dodaj lekcje').first().click();
  for (const title of [one, other]) {
    await panel.searchUntil(panel.frame.getByRole('searchbox', { name: 'Szukaj materiału' }), title, () => panel.button(`Dodaj: ${title}`).click({ timeout: 2000 }));
  }
  const modules = panel.frame.locator('app-course-program section');
  const lessons = modules.first().locator('.lesson .name a');
  await expect(lessons).toHaveText([one, other]);

  await panel.button(`Przesuń lekcję: ${one}`).press('ArrowDown');
  await expect(lessons).toHaveText([other, one]);
  await panel.button(`Przesuń lekcję: ${one}`).dragTo(modules.last().locator('.empty'));
  await expect(modules.last().locator('.lesson .name a')).toHaveText([one]);
  await expect(lessons).toHaveText([other]);
  await panel.save();
});

test('what was typed is saved before leaving; what cannot be saved is asked about', async ({ panel, page, name }) => {
  await panel.open('#/courses');
  await panel.create('Nowy kurs', name('wyjście'));
  await page.route('**/v1/materials/editorial/course-versions/**', route => (route.request().method() === 'PUT' ? route.abort() : route.continue()));
  await panel.title.fill(name('wyjście zmienione'));
  await panel.goTo('Kursy');
  await panel.answer('Anuluj');
  await expect(panel.title).toHaveValue(name('wyjście zmienione'));
  await panel.goTo('Kursy');
  await panel.answer('Wyjdź');
  await expect(panel.frame.getByRole('heading', { name: 'Kursy' })).toBeVisible();
});

test('a course is duplicated with its modules, deleted into the bin and restored from it', async ({ panel, page, name }) => {
  const copy = `${name('oryginał')} (kopia)`;
  await panel.open('#/courses');
  await panel.create('Nowy kurs', name('oryginał'));
  await panel.button('Dodaj moduł').click();
  await panel.frame.getByRole('textbox', { name: 'Tytuł modułu' }).fill('Moduł kopiowany');
  await panel.save();

  await panel.inBar('Więcej').click();
  await panel.frame.getByRole('button', { name: /^Duplikuj kurs/ }).click();
  await expect(panel.title).toHaveValue(copy);
  await expect(panel.frame.getByRole('textbox', { name: 'Tytuł modułu' })).toHaveValue('Moduł kopiowany');
  await panel.expectState('Szkic');

  await panel.inBar('Więcej').click();
  await panel.button('Usuń kurs').click();
  await panel.answer('Usuń');
  const bin = panel.frame.getByRole('button', { name: /^Kosz/ });
  await expect(bin).toHaveText(/[1-9]/); // the tab says how many wait there
  await bin.click();
  const restored = page.waitForResponse(response => response.url().endsWith('/restore') && response.status() === 204);
  await panel.frame.locator('.item', { hasText: copy }).first().getByRole('button', { name: 'Przywróć' }).click(); // earlier runs left theirs there too
  await restored;
  await panel.frame.getByRole('button', { name: /^Wszystkie/ }).click();
  await expect(panel.frame.getByRole('link', { name: copy }).first()).toBeVisible();
});
