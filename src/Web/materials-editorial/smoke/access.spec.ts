import { expect, test } from './fixtures';

test('each role is offered its own step only', async ({ panel, page, name }) => {
  const signIn = async (user: string) => {
    const sent = page.waitForResponse(response => response.url().includes(`/dev/token?userType=${user}`));
    await page.getByLabel('Użytkownik').selectOption(user);
    await sent;
    await expect(page.getByRole('status')).toContainText('token wysłany');
  };
  const offered = (action: string) => panel.frame.locator('.version-bar').getByRole('button', { name: action, exact: true });

  await panel.open();
  await expect(page.getByRole('status')).toContainText('token wysłany'); // the first token must not come after the next one
  await signIn('author');
  await panel.writeMaterial(name('role'));
  await panel.act('Wyślij do recenzji');
  await panel.expectState('W recenzji');
  await expect(offered('Zatwierdź')).toHaveCount(0);
  await expect(offered('Więcej')).toHaveCount(0);

  await signIn('reviewer');
  await panel.act('Zatwierdź');
  await panel.expectState('Zatwierdzona');
  await expect(offered('Opublikuj')).toHaveCount(0);

  await signIn('publisher');
  await panel.act('Opublikuj');
  await panel.expectState('Opublikowana');
});

test('a token the API refuses is replaced and the call repeated', async ({ panel, page }) => {
  let given = 0;
  await page.route('**/dev/token*', async route => {
    given++;
    if (given > 1) return route.continue();
    return route.fulfill({ json: { accessToken: 'stary.niewazny.token' }, headers: { 'access-control-allow-origin': '*' } });
  });
  const refused = page.waitForResponse(response => response.status() === 401);
  await panel.open();
  await refused;
  await expect(panel.frame.getByRole('table')).toBeVisible();
  await expect(panel.frame.getByRole('columnheader', { name: 'English' })).toBeVisible();
  await expect(panel.frame.getByRole('alert')).toHaveCount(0);
  expect(given).toBe(2);
});

test('a page of another origin cannot show the panel', async ({ page, panel }) => {
  await page.route('http://foreign.test/', route => route.fulfill({ contentType: 'text/html', body: '<iframe id="panel" src="http://localhost:18120/"></iframe>' }));
  await page.goto('http://foreign.test/');
  await expect(panel.frame.getByText('Panel redakcyjny')).toHaveCount(0);
});
