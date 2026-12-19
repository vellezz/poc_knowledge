import { expect, test } from './fixtures';

test('each role does its own step and the service refuses the others', async ({ panel, page, name }) => {
  const signIn = async (user: string) => {
    const sent = page.waitForResponse(response => response.url().includes(`/dev/token?userType=${user}`));
    await page.getByLabel('Użytkownik').selectOption(user);
    await sent;
    await expect(page.getByRole('status')).toContainText('token wysłany');
  };
  const refused = async (action: string, state: string) => {
    await panel.act(action);
    await expect(panel.frame.getByRole('alert')).toBeVisible();
    await panel.expectState(state);
  };

  await panel.open();
  await expect(panel.frame.getByRole('table')).toBeVisible();
  await signIn('author');
  await panel.writeMaterial(name('role'));
  await panel.act('Wyślij do recenzji');
  await panel.expectState('W recenzji');
  await refused('Zatwierdź', 'W recenzji');

  await signIn('reviewer');
  await panel.act('Zatwierdź');
  await panel.expectState('Zatwierdzona');
  await refused('Opublikuj', 'Zatwierdzona');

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
