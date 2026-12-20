import { expect, Panel, PNG, test } from './fixtures';

test('a material is written, gets a picture, survives a reload and goes to be checked', async ({ panel, page, name }) => {
  await panel.open();
  await panel.writeMaterial(name('sen'));
  await panel.text.click();
  await page.keyboard.press('Control+End');
  await page.keyboard.press('Enter');

  await panel.insert('Liczba');
  await panel.frame.getByRole('textbox', { name: 'Liczba' }).fill('7–9 h');
  await panel.frame.getByLabel('Co oznacza').fill('snu na dobę');

  await panel.insert('Obraz');
  const library = panel.frame.locator('app-media-library');
  await library.locator('input[type=file]').setInputFiles({ name: 'smoke.png', mimeType: 'image/png', buffer: PNG });
  await expect(library).toBeHidden();
  await panel.frame.getByLabel('Co widać na obrazie').fill('Czerwony kwadrat');
  await panel.save();

  await panel.open(await panel.hash());
  await expect(panel.title).toHaveValue(name('sen'));
  await expect(panel.text).toContainText('7–9 h');
  await expect.poll(() => panel.text.locator('img').evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);

  await panel.act('Poproś o sprawdzenie', 'Poproś');
  await panel.expectState('Czeka na sprawdzenie');
  await expect(panel.text).toHaveAttribute('contenteditable', 'false');
});

test('blocks are inserted with a slash, moved, named and linked to', async ({ panel, page, name }) => {
  await panel.open();
  await panel.writeMaterial(name('bloki'));
  await page.keyboard.press('Escape');
  await panel.text.click();
  await page.keyboard.press('Control+End');
  await page.keyboard.press('Enter');
  await page.keyboard.type('/nagł');
  await page.keyboard.press('Enter');
  await page.keyboard.type('Wieczorem');
  const heading = panel.text.getByRole('heading', { name: 'Wieczorem' });
  await expect(heading).toBeVisible();
  await expect(panel.text).not.toContainText('/nagł');

  await heading.hover();
  await panel.button('Menu bloku').click();
  await panel.button('Przesuń wyżej Alt ↑').click();
  await expect(panel.text.locator(':scope > *').first()).toHaveText('Wieczorem');

  await heading.hover();
  await panel.button('Menu bloku').click();
  await panel.frame.getByRole('button', { name: 'Dodaj kotwicę' }).click();
  await panel.question.getByRole('textbox').fill('wieczor');
  await panel.question.getByRole('button').last().click();

  await panel.text.getByText('Treść.').dblclick({ position: { x: 15, y: 12 } });
  await page.keyboard.press('Control+k');
  const dialog = panel.frame.getByRole('dialog', { name: /link/i });
  await dialog.getByLabel('Dokąd prowadzi').fill('#wieczor');
  await dialog.getByRole('group', { name: 'Podpowiedzi' }).getByRole('button').first().click();
  await dialog.getByRole('button', { name: /^(Dodaj|Wstaw)/ }).last().click();
  await panel.save();
  await panel.open(await panel.hash());
  await expect(panel.text.locator('a')).toHaveText(/Treść/);
});

test('a version is sent back, published, withdrawn, changed and translated', async ({ panel, name }) => {
  await panel.open();
  await panel.writeMaterial(name('obieg'));
  await panel.openMore('Więcej ustawień');
  await panel.frame.getByLabel('Kiedy przejrzeć ponownie').fill('2030-01-15');

  await panel.act('Poproś o sprawdzenie', 'Poproś');
  await panel.expectState('Czeka na sprawdzenie');
  await panel.act('Odeślij z uwagami', 'Odeślij', 'Dodaj źródła');
  await panel.expectState('Szkic');
  await expect(panel.frame.getByText('Dodaj źródła')).toBeVisible();
  await expect(panel.frame.getByLabel('Kiedy przejrzeć ponownie')).toHaveValue('2030-01-15');
  await panel.publish();
  await panel.act('Wycofaj', 'Wycofaj', 'Nieaktualne zalecenia');
  await panel.expectState('Wycofane');
  await panel.button('Historia zmian').click();
  const history = panel.frame.getByRole('dialog', { name: 'Historia zmian' });
  await expect(history.getByText('Nieaktualne zalecenia')).toBeVisible();
  await history.getByRole('button', { name: 'Zamknij' }).click();

  await panel.button('Zmień').click();
  await panel.expectState('Szkic');
  await expect(panel.text).toContainText('Treść.');
  await panel.button('Dodaj angielski').click();
  await expect(panel.frame.locator('.bar').getByRole('link', { name: 'Angielski' })).toHaveAttribute('aria-current', 'true');

  await panel.goTo('Materiały');
  await panel.frame.getByRole('searchbox', { name: 'Szukaj' }).fill(name('obieg'));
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
  await other.title.press('Control+s');
  const reload = other.button('Wczytaj aktualną wersję');
  await expect(reload).toBeVisible();
  await expect(other.title).toHaveValue(name('drugi'));

  await reload.click();
  await other.answer('Wczytaj');
  await expect(other.title).toHaveValue(name('pierwszy'));
  await other.title.fill(name('trzeci'));
  await other.save();
});

test('an unfinished material says what it needs and a pasted page keeps its links', async ({ panel }) => {
  await panel.open();
  await panel.button('Nowy materiał').click();
  await panel.button('Utwórz').click();
  await expect(panel.title).toBeVisible();

  await panel.inBar('Poproś o sprawdzenie').click();
  await expect(panel.question).toHaveCount(0);
  await panel.button('Zaznacz, kiedy materiał jest przeczytany').click();
  await expect(panel.frame.getByRole('checkbox', { name: 'Po przewinięciu tekstu' })).toBeFocused();
  await panel.expectState('Szkic');

  await panel.text.evaluate(text => {
    const data = new DataTransfer();
    data.setData('text/html', '<h1>Tytuł</h1><p><a href="https://example.com/sen">link</a><img src="file:///a.png"></p>');
    text.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
  });
  await expect(panel.text.locator('h2')).toHaveText('Tytuł');
  await expect(panel.frame.locator('.losses')).toBeVisible();
  await panel.title.fill('Bez ukończenia');
  await panel.save();
});

test('the list is one table: views in tabs, filters beside the search, an order from the headings', async ({ panel, page, name }) => {
  const [first, second] = [name('lista a'), name('lista b')];
  await panel.open();
  for (const title of [first, second]) {
    await panel.writeMaterial(title);
    await panel.save();
    await panel.goTo('Materiały');
  }
  const list = panel.frame.locator('app-subject-list');
  const names = list.locator('.item .name');
  const tab = (words: RegExp) => panel.frame.getByRole('group', { name: 'Pokaż' }).getByRole('button', { name: words });

  // An index of the search follows what was saved a moment later, so the text is typed again until both are found.
  const box = panel.frame.getByRole('searchbox', { name: 'Szukaj' });
  await expect(async () => {
    await box.fill('');
    await page.waitForTimeout(500);
    await box.fill(first.slice(0, -1));
    await expect(names).toHaveText([second, first], { timeout: 2000 }); // changed last, shown first
  }).toPass();
  await expect(tab(/^Wszystkie 2$/)).toBeVisible();
  await expect(tab(/^Szkice 2$/)).toBeVisible();
  await expect(tab(/^Opublikowane 0$/)).toBeVisible();
  await expect(list.getByRole('status')).toHaveText('1–2 z 2');

  await panel.button('Tytuł').click();
  await expect(names).toHaveText([first, second]);
  await panel.button('Tytuł').click();
  await expect(names).toHaveText([second, first]);

  await tab(/^Opublikowane/).click();
  await expect(list.getByText('Nic nie pasuje do wyszukiwania i filtrów w tym widoku.')).toBeVisible();
  await tab(/^Szkice/).click();
  await expect(names).toHaveCount(2);

  // Both are marked and sent for a review at once.
  await panel.frame.getByRole('checkbox', { name: 'Zaznacz wszystkie na stronie' }).check();
  await panel.button('Poproś o sprawdzenie (2)').click();
  await panel.answer('Poproś');
  await expect(panel.frame.getByText('Zrobione: 2.')).toBeVisible();
  await expect(tab(/^Do sprawdzenia 2$/)).toBeVisible();
  await tab(/^Do sprawdzenia/).click();
  await expect(names).toHaveCount(2);

  await panel.frame.getByRole('combobox', { name: 'Rodzaj' }).selectOption({ label: 'Wideo' });
  await expect(list.getByText('Nic nie pasuje')).toBeVisible();
  await panel.button('Wyczyść filtry').click();
  await expect(panel.frame.getByRole('combobox', { name: 'Rodzaj' })).toHaveValue('');
  await expect(panel.frame.getByRole('searchbox', { name: 'Szukaj' })).toHaveValue('');
});
