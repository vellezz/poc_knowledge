import { expect, type Panel, test } from './fixtures';

async function history(panel: Panel) {
  await panel.button('Historia zmian').click();
  return panel.frame.getByRole('dialog', { name: 'Historia zmian' });
}

test('a published version can be opened and withdrawn while a newer draft waits; the draft is discarded', async ({ panel, page, name }) => {
  await panel.open();
  await panel.writeMaterial(name('wersje'));
  await panel.publish();
  await panel.button('Zmień').click();
  await panel.expectState('Szkic');
  await panel.title.fill(name('wersje nowe'));
  await panel.save();

  await (await history(panel)).getByRole('link', { name: 'Porównaj z wersją 1' }).click();
  await expect(panel.frame.getByRole('region', { name: 'Tytuł' })).toContainText(name('wersje nowe'));
  await expect(panel.frame.getByText('Treść jest taka sama.')).toBeVisible();
  await panel.frame.getByRole('link', { name: 'Wróć' }).click();

  await (await history(panel)).getByRole('link', { name: 'Wersja 1, opublikowana' }).click();
  await panel.expectState('Opublikowane');
  await panel.act('Wycofaj');
  await panel.expectState('Wycofane');
  await expect(panel.button('Zmień')).toHaveCount(0); // there is a draft already

  await panel.frame.getByRole('link', { name: 'Otwórz nowszy szkic' }).click();
  await panel.expectState('Szkic');
  await panel.inBar('Więcej').click();
  await panel.button('Porzuć szkic').click();
  await panel.answer('Porzuć');
  await panel.expectState('Wycofane');

  await panel.inBar('Więcej').click();
  await panel.button('Usuń materiał').click();
  await panel.answer('Usuń');
  await panel.frame.getByRole('searchbox', { name: 'Szukaj' }).fill(name('wersje'));
  await expect(panel.frame.getByText('Nic nie pasuje')).toBeVisible();

  // The deleted material waits in the bin and comes back from it.
  await panel.frame.getByRole('button', { name: /^Kosz/ }).click();
  const restored = page.waitForResponse(response => response.url().endsWith('/restore') && response.status() === 204);
  await panel.searchUntil(panel.frame.getByRole('searchbox', { name: 'Szukaj' }), name('wersje'), () => expect(panel.frame.locator('.item', { hasText: name('wersje') }).first()).toBeVisible({ timeout: 2000 }));
  await panel.frame.locator('.item', { hasText: name('wersje') }).first().getByRole('button', { name: 'Przywróć' }).click(); // earlier runs left theirs there too
  await restored;
  await panel.frame.getByRole('button', { name: /^Wszystkie/ }).click();
  await expect(panel.frame.getByRole('link', { name: name('wersje') }).first()).toBeVisible();

  // Deleted again, it is removed from the bin for good, after a confirmation in place.
  await panel.frame.getByRole('checkbox', { name: `Zaznacz: ${name('wersje')}` }).first().check();
  await panel.frame.getByRole('group', { name: 'Zaznaczone' }).getByRole('button', { name: 'Usuń' }).click();
  await panel.answer('Usuń');
  await panel.frame.getByRole('button', { name: /^Kosz/ }).click();
  const row = panel.frame.locator('.item', { hasText: name('wersje') });
  await expect(row.first()).toBeVisible(); // earlier runs left theirs there too
  await row.first().getByRole('button', { name: /^Usuń na stałe/ }).click();
  const sure = panel.frame.getByRole('alertdialog', { name: 'Potwierdź usunięcie na stałe' });
  await expect(sure).toContainText(name('wersje'));
  await sure.getByRole('button', { name: 'Usuń na stałe' }).click();
  await expect(panel.frame.getByText('Usunięto na stałe: 1.')).toBeVisible();
});

test('a translation falls behind its source and is confirmed as current', async ({ panel, name }) => {
  await panel.open();
  await panel.writeMaterial(name('źródło'));
  await panel.publish();
  const polish = await panel.hash();
  await panel.button('Dodaj angielski').click();
  await panel.expectState('Szkic');
  await panel.title.fill(name('translation'));
  await panel.publish();
  const english = await panel.hash();

  await panel.open(polish);
  await panel.button('Zmień').click();
  await panel.expectState('Szkic');
  await panel.text.click();
  await panel.page.keyboard.press('Control+End');
  await panel.page.keyboard.type(' Nowe zalecenie.');
  await panel.publish();

  await panel.open(english);
  const stale = panel.frame.locator('.stale');
  await expect(stale).toBeVisible();
  await panel.button('Zmień').click();
  await panel.expectState('Szkic');
  await stale.getByRole('link', { name: 'Zobacz, co się zmieniło' }).click();
  await expect(panel.frame.getByRole('region', { name: 'Akapit: zmieniono' })).toContainText('Nowe zalecenie.');
  await panel.frame.getByRole('link', { name: 'Wróć' }).click();
  await panel.button('Tłumaczenie jest aktualne').click();
  await expect(stale).toHaveCount(0);
  await panel.publish();
  await expect(stale).toHaveCount(0);
});

test('a draft saves itself and is shown as a reader gets it on every device', async ({ panel, name }) => {
  await panel.open();
  await panel.writeMaterial(name('autozapis'));
  await panel.expectSaved();
  await panel.button('Podgląd').click();
  await expect(panel.frame.getByRole('heading', { name: name('autozapis') })).toBeVisible();
  await expect(panel.button('Wstaw')).toHaveCount(0);
  for (const [device, look] of [['Telefon', 'phone'], ['Tablet', 'tablet'], ['Komputer', 'pc']]) {
    await panel.button(device).click();
    await expect(panel.frame.locator(`.paper.${look}`)).toBeVisible();
  }
  await panel.button('Wróć do edycji').click();
  await expect(panel.button('Wstaw')).toBeVisible();
});

test('saving with the keyboard leaves the cursor in the title, and a question is answered from the keyboard', async ({ panel, page, name }) => {
  await panel.open('#/materials');
  await panel.create('Nowy materiał', name('Kursor'));

  await panel.title.press('Control+s');
  await page.keyboard.type(' dalej'); // typed at once, while the draft is being saved
  await panel.expectSaved();
  await expect(panel.title).toBeFocused();
  await expect(panel.title).toHaveValue(/Kursor.* dalej$/);

  // The question takes the keyboard, is left with Escape and gives the keyboard back.
  await panel.inBar('Więcej').click();
  await panel.button('Usuń materiał').click();
  await expect(panel.question).toBeVisible();
  await expect(panel.question.getByRole('button', { name: 'Anuluj' })).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(panel.question).toBeHidden();
  await expect(panel.title).toHaveValue(/dalej$/);
});
