import { expect, test } from './fixtures';

test('everyone is offered the steps they may take only', async ({ panel, page, name }) => {
  const signIn = async (user: string) => {
    const sent = page.waitForResponse(response => response.url().includes(`/dev/token?userType=${user}`));
    await page.getByLabel('Użytkownik').selectOption(user);
    await sent;
    await expect(page.getByRole('status')).toContainText('token wysłany');
  };

  await panel.open();
  await expect(page.getByRole('status')).toContainText('token wysłany'); // the first token must not come after the next one
  await signIn('author');
  await panel.writeMaterial(name('role'));
  await expect(panel.inBar('Opublikuj')).toHaveCount(0);
  await panel.act('Poproś o sprawdzenie', 'Poproś');
  await panel.expectState('Czeka na sprawdzenie');
  await expect(panel.inBar('Zatwierdź')).toHaveCount(0);
  await panel.act('Wycofaj prośbę', 'Wycofaj');
  await panel.expectState('Szkic');
  await panel.act('Poproś o sprawdzenie', 'Poproś');
  await panel.expectState('Czeka na sprawdzenie');

  // What is said about the version stays with it for the one who checks it.
  await panel.frame.getByRole('group', { name: 'Co pokazać po prawej' }).getByRole('button', { name: /^Uwagi/ }).click();
  await panel.frame.getByRole('textbox', { name: 'Twoja uwaga' }).fill('Zerknij na wstęp.');
  await panel.button('Dodaj uwagę').click();
  await expect(panel.frame.locator('.talk .said')).toHaveText(['Zerknij na wstęp.']);

  await signIn('reviewer');
  await panel.act('Zatwierdź');
  await panel.expectState('Sprawdzone');
  await expect(panel.inBar('Opublikuj')).toHaveCount(0);

  await signIn('publisher');
  // The one who publishes may leave it for later, and take the plan back.
  await expect(panel.frame.locator('.plan')).toBeVisible();
  await panel.frame.getByLabel('Opublikuj później').fill('2099-01-03T08:00');
  await panel.button('Zaplanuj publikację').click();
  await expect(panel.frame.locator('.plan')).toContainText('Opublikuje się sama 3 stycznia 2099 o 08:00');
  await panel.button('Odwołaj termin').click();
  await expect(panel.button('Zaplanuj publikację')).toBeVisible();
  await panel.publish();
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
  await expect(panel.button('Nowy materiał')).toBeVisible();
  await expect(panel.frame.locator('.waiting')).toHaveCount(0);
  await expect(panel.frame.getByRole('alert')).toHaveCount(0);
  expect(given).toBe(2);
});

test('a page of another origin cannot show the panel', async ({ page, panel }) => {
  await page.route('http://foreign.test/', route => route.fulfill({ contentType: 'text/html', body: '<iframe id="panel" src="http://localhost:18120/"></iframe>' }));
  await page.goto('http://foreign.test/');
  await expect(panel.frame.getByText('Redakcja')).toHaveCount(0);
});
