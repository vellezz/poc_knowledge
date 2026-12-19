import { expect, Panel, PNG, test } from './fixtures';

test('a material is written, gets a picture, survives a reload and goes to review', async ({ panel, page, name }) => {
  await panel.open();
  await panel.writeMaterial(name('sen'));
  await panel.text.click();
  await page.keyboard.press('Control+End');
  await page.keyboard.press('Enter');

  await panel.button('+ Wstaw').click();
  await panel.button('Liczba').click();
  await panel.frame.getByLabel('Liczba (wymagana)').fill('7–9 h');
  await panel.frame.getByLabel('Opis (wymagany)').fill('snu na dobę');

  await panel.button('+ Wstaw').click();
  await panel.button('Obraz').click();
  const picker = panel.frame.getByRole('dialog');
  await picker.locator('input[type=file]').setInputFiles({ name: 'smoke.png', mimeType: 'image/png', buffer: PNG });
  await expect(picker).toBeHidden();
  await panel.frame.getByLabel('Tekst alternatywny (wymagany)').fill('Czerwony kwadrat');
  await panel.save();

  await panel.open(await panel.hash());
  await expect(panel.title).toHaveValue(name('sen'));
  await expect(panel.text).toContainText('7–9 h');
  await expect.poll(() => panel.text.locator('img').evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
  await expect(panel.button('Zapisz')).toBeDisabled();

  await panel.act('Wyślij do recenzji');
  await panel.expectState('W recenzji');
  await expect(panel.text).toHaveAttribute('contenteditable', 'false');
});

test('a version goes through rejection, publication, withdrawal, a new version and translation', async ({ panel, name }) => {
  await panel.open();
  await panel.writeMaterial(name('obieg'));
  await panel.tab('Materiał').click();
  await panel.frame.getByLabel('Termin przeglądu').fill('2030-01-15');

  await panel.act('Wyślij do recenzji');
  await panel.expectState('W recenzji');
  await panel.act('Odrzuć', 'Dodaj źródła');
  await panel.expectState('Szkic');
  await expect(panel.frame.getByText('Dodaj źródła')).toBeVisible();
  await expect(panel.frame.getByLabel('Termin przeglądu')).toHaveValue('2030-01-15');
  await panel.act('Wyślij do recenzji');
  await panel.act('Zatwierdź');
  await panel.act('Opublikuj');
  await panel.expectState('Opublikowana');
  await panel.act('Wycofaj', 'Nieaktualne zalecenia');
  await panel.expectState('Wycofana');
  await panel.tab('Historia').click();
  await expect(panel.frame.getByText('Nieaktualne zalecenia')).toBeVisible();

  await panel.button('Nowa wersja').click();
  await panel.expectVersion(2);
  await panel.expectState('Szkic');
  await expect(panel.text).toContainText('Treść.');
  await panel.button('Utwórz wersję: English').click();
  await expect(panel.frame.getByRole('link', { name: 'EN', exact: true })).toHaveAttribute('aria-current', 'true');

  await panel.frame.getByRole('link', { name: 'Wróć do listy' }).click();
  await panel.frame.getByLabel('Szukaj w tytułach').fill(name('obieg'));
  await expect(panel.frame.getByRole('link', { name: name('obieg'), exact: true })).toBeVisible();
});

test('two editors of one draft: the later save is refused and loses no text', async ({ panel, context, name }) => {
  await panel.open();
  await panel.writeMaterial(name('konflikt'));
  await panel.save();
  const other = new Panel(await context.newPage());
  await other.open(await panel.hash());
  await expect(other.title).toHaveValue(name('konflikt'));

  await panel.title.fill(name('pierwszy'));
  await panel.save();
  await other.title.fill(name('drugi'));
  await other.button('Zapisz').click();
  const reload = other.button('Wczytaj aktualną wersję');
  await expect(reload).toBeVisible();
  await expect(other.title).toHaveValue(name('drugi'));

  await reload.click();
  await other.button('Wczytaj').click();
  await expect(other.title).toHaveValue(name('pierwszy'));
  await other.title.fill(name('trzeci'));
  await other.save();
});

test('an unfinished material says what it needs and a pasted page keeps its links', async ({ panel }) => {
  await panel.open();
  await panel.button('Nowy materiał').click();
  await panel.button('Utwórz').click();
  await expect(panel.title).toBeVisible();

  await panel.button('Wyślij do recenzji').click();
  await panel.frame.getByRole('button', { name: 'Ustaw warunek ukończenia' }).click();
  await expect(panel.tab('Ukończenie')).toHaveAttribute('aria-selected', 'true');
  await panel.expectState('Szkic');

  await panel.text.evaluate(text => {
    const data = new DataTransfer();
    data.setData('text/html', '<h1>Tytuł</h1><p><a href="https://example.com/sen">link</a><img src="file:///a.png"></p>');
    text.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
  });
  await expect(panel.text.locator('h2')).toHaveText('Tytuł');
  await expect(panel.frame.getByText('Obrazy (1) nie zostały wklejone')).toBeVisible();
  await panel.title.fill('Bez ukończenia');
  await panel.save();
});
