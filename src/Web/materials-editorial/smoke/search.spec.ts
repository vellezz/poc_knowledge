import { expect, test } from './fixtures';

test('the search of the panel finds a material by its title and opens it', async ({ panel, name }) => {
  await panel.open('#/materials');
  await panel.writeMaterial(name('do znalezienia'));
  await panel.save();
  await panel.goTo('Materiały');

  await panel.button('Szukaj w panelu').click();
  const search = panel.frame.getByRole('searchbox', { name: 'Szukaj w panelu' });
  await panel.searchUntil(search, name('do znalezienia'), () => expect(panel.frame.getByRole('option', { name: name('do znalezienia') })).toBeVisible({ timeout: 1500 }));
  await search.press('Enter');
  await expect(panel.title).toHaveValue(name('do znalezienia'));
});

test('the search of the panel is left with its button, with a click beside it and with one Escape', async ({ panel }) => {
  await panel.open('#/materials');
  const search = panel.frame.getByRole('searchbox', { name: 'Szukaj w panelu' });
  const openIt = async () => {
    await panel.button('Szukaj w panelu').click();
    await expect(search).toBeVisible();
  };

  await openIt();
  await panel.button('Zamknij').click();
  await expect(search).toBeHidden();

  await openIt();
  await panel.frame.locator('body').click({ position: { x: 10, y: 400 } });
  await expect(search).toBeHidden();

  await openIt();
  await search.fill('cokolwiek');
  await search.press('Escape');
  await expect(search).toBeHidden();
});

test('the panel on the right is made wider and narrower, and the document takes the rest', async ({ panel, name }) => {
  await panel.open('#/materials');
  await panel.create('Nowy materiał', name('szerokość'));
  const side = panel.frame.getByRole('complementary', { name: 'Ustawienia' });
  const paper = panel.frame.locator('.paper');
  const width = async (of: typeof side) => (await of.boundingBox())!.width;
  const before = { side: await width(side), paper: await width(paper) };

  const splitter = panel.frame.getByRole('separator', { name: 'Szerokość panelu po prawej' });
  await splitter.focus();
  for (let press = 0; press < 3; press++) await splitter.press('ArrowRight');
  expect(await width(side)).toBeLessThan(before.side);
  expect(await width(paper)).toBeGreaterThan(before.paper);

  const box = (await splitter.boundingBox())!;
  await panel.page.mouse.move(box.x, box.y + 200);
  await panel.page.mouse.down();
  await panel.page.mouse.move(box.x - 300, box.y + 200, { steps: 5 });
  await panel.page.mouse.up();
  expect(await width(side)).toBeGreaterThan(before.side + 150);
});

test('the sheet is shown bigger and smaller as in a word processor, whatever the panel on the right does', async ({ panel, name }) => {
  await panel.open('#/materials');
  await panel.writeMaterial(name('kartka'));
  const paper = panel.frame.locator('.paper');
  const width = async () => Math.round((await paper.boundingBox())!.width);
  const zoom = panel.frame.getByRole('group', { name: 'Powiększenie kartki' });
  const usual = await width();

  for (let press = 0; press < 5; press++) await zoom.getByRole('button', { name: 'Powiększ', exact: true }).click();
  await expect(zoom).toContainText('150%');
  expect(Math.abs((await width()) - usual * 1.5)).toBeLessThan(2);

  // Text is still written where the cursor is put.
  await panel.text.click();
  await panel.page.keyboard.type(' Dopisane.');
  await expect(panel.text).toContainText('Dopisane.');

  for (let press = 0; press < 20; press++) {
    const smaller = zoom.getByRole('button', { name: 'Pomniejsz', exact: true });
    if (await smaller.isDisabled()) break;
    await smaller.click();
  }
  await expect(zoom).toContainText('50%');
  expect(Math.abs((await width()) - usual * 0.5)).toBeLessThan(2);

  await zoom.getByRole('button', { name: /wróć do 100%/ }).click();
  expect(await width()).toBe(usual);
});
