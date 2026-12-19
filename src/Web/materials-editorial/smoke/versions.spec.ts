import { expect, test } from './fixtures';

test('an older published version can be opened and withdrawn while a newer draft waits; the draft is discarded', async ({ panel, name }) => {
  await panel.open();
  await panel.writeMaterial(name('wersje'));
  await panel.publish();
  await panel.button('Nowa wersja').click();
  await panel.expectVersion(2);
  await panel.title.fill(name('wersje nowe'));
  await panel.save();

  await panel.frame.getByRole('link', { name: 'Porównaj' }).click();
  await expect(panel.frame.getByRole('region', { name: 'Tytuł' })).toContainText(name('wersje nowe'));
  await expect(panel.frame.getByText('Treść jest taka sama.')).toBeVisible();
  await panel.frame.getByRole('link', { name: 'Wróć do wersji' }).click();

  await panel.frame.getByRole('link', { name: 'Wróć do listy' }).click();
  await panel.frame.getByLabel('Szukaj w tytułach').fill(name('wersje'));
  const row = panel.frame.getByRole('row').filter({ hasText: name('wersje nowe') });
  await expect(row.getByText('Szkic')).toBeVisible();
  await row.getByRole('link', { name: /wersja 1$/ }).click();
  await panel.expectState('Opublikowana');
  await panel.act('Wycofaj');
  await panel.expectState('Wycofana');
  await expect(panel.button('Nowa wersja')).toHaveCount(0); // there is a draft already

  await panel.frame.getByLabel('Wersja', { exact: true }).selectOption({ label: 'wersja 2 · szkic' });
  await panel.expectState('Szkic');
  await panel.button('Więcej').click();
  await panel.button('Porzuć szkic').click();
  await panel.answer('Porzuć');
  await panel.expectState('Wycofana');
  await expect(panel.frame.getByText('wersja 1', { exact: false }).first()).toBeVisible();

  await panel.frame.getByRole('link', { name: 'Wróć do listy' }).click();
  await expect(panel.frame.getByLabel('Szukaj w tytułach')).toHaveValue(name('wersje')); // the filter is still there
  await panel.button(`Usuń: ${name('wersje')}`).click();
  await panel.answer('Usuń');
  await expect(panel.frame.getByText('Brak materiałów')).toBeVisible();
});

test('a translation falls behind its source and is confirmed as current', async ({ panel, name }) => {
  await panel.open();
  await panel.writeMaterial(name('źródło'));
  await panel.publish();
  const polish = await panel.hash();
  await panel.button('Utwórz wersję: English').click();
  await panel.title.fill(name('translation'));
  await panel.publish();
  const english = await panel.hash();

  await panel.open(polish);
  await panel.button('Nowa wersja').click();
  await panel.expectVersion(2);
  await panel.text.click();
  await panel.page.keyboard.press('Control+End');
  await panel.page.keyboard.type(' Nowe zalecenie.');
  await panel.tab('Materiał').click();
  await panel.frame.getByLabel(/Duża zmiana/).check();
  await panel.publish();

  await panel.open(english);
  await expect(panel.frame.getByText('Nieaktualne', { exact: true })).toBeVisible();
  await panel.button('Nowa wersja').click();
  await panel.expectVersion(2);
  await panel.frame.getByRole('link', { name: 'Zobacz, co się zmieniło' }).click();
  await expect(panel.frame.getByRole('region', { name: 'Akapit: zmieniono' })).toContainText('Nowe zalecenie.');
  await panel.frame.getByRole('link', { name: 'Wróć do wersji' }).click();
  await panel.button('Tłumaczenie jest aktualne').click();
  await expect(panel.frame.getByText('Nieaktualne', { exact: true })).toHaveCount(0);
  await panel.publish();
  await expect(panel.frame.getByText('Nieaktualne', { exact: true })).toHaveCount(0);
});

test('a draft saves itself and is shown as a reader gets it', async ({ panel, name }) => {
  test.setTimeout(60_000);
  await panel.open();
  await panel.writeMaterial(name('autozapis'));
  await expect(panel.frame.getByText('Niezapisane zmiany')).toBeVisible();
  await expect(panel.frame.getByText(/^Zapisano /)).toBeVisible({ timeout: 40_000 });
  await panel.button('Podgląd').click();
  await expect(panel.frame.getByRole('heading', { name: name('autozapis') })).toBeVisible();
  await expect(panel.button('+ Wstaw')).toBeHidden();
  await panel.button('Zamknij podgląd').click();
  await expect(panel.button('+ Wstaw')).toBeVisible();
});
