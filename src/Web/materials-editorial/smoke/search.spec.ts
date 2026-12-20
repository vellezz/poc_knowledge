import { expect, test } from './fixtures';

test('the search of the panel finds a material by its title and opens it', async ({ panel, name }) => {
  await panel.open('#/materials');
  await panel.writeMaterial(name('do znalezienia'));
  await panel.save();
  await panel.goTo('Materiały');

  await panel.button('Szukaj w panelu').click();
  const search = panel.frame.getByRole('searchbox', { name: 'Szukaj w panelu' });
  await search.fill(name('do znalezienia'));
  await expect(panel.frame.getByRole('option', { name: name('do znalezienia') })).toBeVisible();
  await search.press('Enter');
  await expect(panel.title).toHaveValue(name('do znalezienia'));
});
