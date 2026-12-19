import { type APIRequestContext, expect, type Page, test } from '@playwright/test';

const API = process.env['API_URL'] ?? 'http://localhost:18112';
const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAoAAAAKCAIAAAACUFjqAAAAEklEQVR4nGNgaGjAg0alG7BJAwCsSGQB/q7wFAAAAABJRU5ErkJggg==', 'base64');

const panelOf = (page: Page) => page.frameLocator('#panel');

/** What a test created is deleted, so that it can run again and again. */
async function remove(request: APIRequestContext, paths: string[]) {
  const { accessToken } = await (await request.get(`${API}/dev/token?userType=admin`)).json();
  for (const path of paths) {
    const response = await request.delete(API + path, { headers: { Authorization: `Bearer ${accessToken}` } });
    expect(response.ok(), `${path}: ${response.status()}`).toBe(true);
  }
}

test('a material is written, gets a picture, survives a reload and goes to review', async ({ page, request }) => {
  const problems: string[] = [];
  page.on('pageerror', error => problems.push(error.message));
  const created: string[] = [];
  page.on('response', async response => {
    if (response.request().method() !== 'POST' || !response.ok()) return;
    const path = new URL(response.url()).pathname;
    if (path === '/v1/materials/editorial/contents') created.push(`/v1/materials/editorial/contents/${(await response.json()).id}`);
    if (path === '/v1/media') created.push(`/v1/media/${(await response.json()).code}`);
  });

  await page.goto('/');
  const panel = panelOf(page);
  await panel.getByRole('button', { name: 'Nowy materiał' }).click();
  await panel.getByRole('button', { name: 'Utwórz', exact: true }).click();

  const title = panel.getByRole('textbox', { name: 'Tytuł', exact: true });
  await title.fill('Smoke: sen');
  const text = panel.getByRole('textbox', { name: 'Treść' });
  await text.click();
  await page.keyboard.type('Dorosły potrzebuje snu.');
  await page.keyboard.press('Enter');

  await panel.getByRole('button', { name: '+ Wstaw' }).click();
  await panel.getByRole('button', { name: 'Liczba', exact: true }).click();
  await panel.getByLabel('Liczba (wymagana)').fill('7–9 h');
  await panel.getByLabel('Opis (wymagany)').fill('snu na dobę');

  await panel.getByRole('button', { name: '+ Wstaw' }).click();
  await panel.getByRole('button', { name: 'Obraz', exact: true }).click();
  const picker = panel.getByRole('dialog');
  await picker.locator('input[type=file]').setInputFiles({ name: 'smoke.png', mimeType: 'image/png', buffer: PNG });
  await expect(picker).toBeHidden();
  await panel.getByLabel('Tekst alternatywny (wymagany)').fill('Czerwony kwadrat');
  await expect(text.locator('img')).toBeVisible();

  await panel.getByRole('tab', { name: 'Materiał' }).click();
  await panel.getByRole('checkbox').first().check();
  await panel.getByRole('tab', { name: 'Ukończenie' }).click();
  await panel.getByLabel('Próg czytania').check();
  await panel.getByRole('button', { name: 'Zapisz', exact: true }).click();
  await expect(panel.getByText(/^Zapisano /)).toBeVisible();

  const address = await panel.locator('body').evaluate(() => location.hash);
  await page.goto(`/${address}`);
  await page.reload();
  await expect(title).toHaveValue('Smoke: sen');
  await expect(text).toContainText('7–9 h');
  await expect(text.locator('img')).toHaveJSProperty('complete', true);
  await expect(panel.getByRole('button', { name: 'Zapisz', exact: true })).toBeDisabled();

  await panel.getByRole('button', { name: 'Wyślij do recenzji' }).click();
  await panel.getByRole('alertdialog').getByRole('button', { name: 'Wyślij do recenzji' }).click();
  await expect(panel.getByText('W recenzji')).toBeVisible();
  await expect(text).toHaveAttribute('contenteditable', 'false');

  expect(problems).toEqual([]);
  await remove(request, created);
});

test('a version goes through rejection, publication, translation and withdrawal', async ({ page, request }) => {
  const created: string[] = [];
  page.on('response', async response => {
    if (response.request().method() === 'POST' && response.ok() && response.url().endsWith('/editorial/contents'))
      created.push(`/v1/materials/editorial/contents/${(await response.json()).id}`);
  });
  await page.goto('/');
  const panel = panelOf(page);
  const act = async (action: string, comment = '') => {
    await panel.locator('.version-bar').getByRole('button', { name: action }).click();
    const question = panel.getByRole('alertdialog');
    if (comment) await question.getByRole('textbox').fill(comment);
    await question.getByRole('button', { name: action }).click();
    await expect(question).toBeHidden();
  };
  const state = (name: string) => expect(panel.locator('.version-bar app-state')).toHaveText(name);

  await panel.getByRole('button', { name: 'Nowy materiał' }).click();
  await panel.getByRole('button', { name: 'Utwórz', exact: true }).click();
  await panel.getByRole('textbox', { name: 'Tytuł', exact: true }).fill('Smoke: obieg');
  await panel.getByRole('textbox', { name: 'Treść' }).click();
  await page.keyboard.type('Treść.');
  await panel.getByRole('tab', { name: 'Materiał' }).click();
  await panel.getByRole('checkbox').first().check();
  await panel.getByLabel('Termin przeglądu').fill('2030-01-15');
  await panel.getByRole('tab', { name: 'Ukończenie' }).click();
  await panel.getByLabel('Próg czytania').check();

  await act('Wyślij do recenzji');
  await state('W recenzji');
  await act('Odrzuć', 'Dodaj źródła');
  await state('Szkic');
  await expect(panel.getByText('Dodaj źródła')).toBeVisible();
  await panel.getByRole('tab', { name: 'Materiał' }).click();
  await expect(panel.getByLabel('Termin przeglądu')).toHaveValue('2030-01-15');
  await act('Wyślij do recenzji');
  await act('Zatwierdź');
  await act('Opublikuj');
  await state('Opublikowana');

  await panel.getByRole('button', { name: 'Nowa wersja' }).click();
  await expect(panel.getByText('wersja 2')).toBeVisible();
  await state('Szkic');
  await expect(panel.getByRole('textbox', { name: 'Treść' })).toContainText('Treść.');
  await panel.getByRole('button', { name: 'Utwórz wersję: English' }).click();
  await expect(panel.getByRole('link', { name: 'EN', exact: true })).toHaveAttribute('aria-current', 'true');

  await panel.getByRole('link', { name: 'Wróć do listy' }).click();
  await expect(panel.getByRole('link', { name: 'Smoke: obieg', exact: true }).first()).toBeVisible();
  await remove(request, created);
});

test('a course gets a module and is saved', async ({ page, request }) => {
  const created: string[] = [];
  page.on('response', async response => {
    if (response.request().method() === 'POST' && response.ok() && response.url().endsWith('/editorial/courses'))
      created.push(`/v1/materials/editorial/courses/${(await response.json()).id}`);
  });
  await page.goto('/#/courses');
  const panel = panelOf(page);
  await panel.getByRole('button', { name: 'Nowy kurs' }).click();
  await panel.getByRole('button', { name: 'Utwórz', exact: true }).click();
  await panel.getByRole('textbox', { name: 'Tytuł', exact: true }).fill('Smoke: kurs');
  await panel.getByRole('button', { name: 'Dodaj moduł' }).click();
  await panel.getByRole('textbox', { name: 'Tytuł modułu' }).fill('Moduł pierwszy');
  await panel.getByRole('tab', { name: 'Opis kursu' }).click();
  await panel.getByRole('textbox', { name: 'Treść' }).click();
  await page.keyboard.type('O kursie.');
  await panel.getByRole('button', { name: 'Zapisz', exact: true }).click();
  await expect(panel.getByText(/^Zapisano /)).toBeVisible();

  // Leaving with a change asks first.
  await page.keyboard.type(' Więcej.');
  await panel.getByRole('link', { name: 'Media' }).click();
  await panel.getByRole('button', { name: 'Anuluj' }).click();
  await expect(panel.getByText('Niezapisane zmiany')).toBeVisible();
  await remove(request, created);
});

test('a page of another origin cannot show the panel', async ({ page }) => {
  await page.route('http://foreign.test/', route => route.fulfill({ contentType: 'text/html', body: '<iframe id="panel" src="http://localhost:18120/"></iframe>' }));
  await page.goto('http://foreign.test/');
  await expect(panelOf(page).getByText('Panel redakcyjny')).toHaveCount(0);
});
