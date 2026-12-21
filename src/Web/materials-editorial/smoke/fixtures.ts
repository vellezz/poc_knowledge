import { crc32, deflateSync } from 'node:zlib';
import { type APIRequestContext, expect, type FrameLocator, type Locator, type Page, test as base } from '@playwright/test';

const API = process.env['API_URL'] ?? 'http://localhost:18112';
const EDITORIAL = '/v1/materials/editorial';

/** The panel as an editor sees it, inside the page of the main application. */
export class Panel {
  readonly frame: FrameLocator;

  constructor(readonly page: Page) {
    this.frame = page.frameLocator('#panel');
  }

  get title() {
    return this.frame.getByRole('textbox', { name: 'Tytuł', exact: true });
  }

  get text() {
    return this.frame.getByRole('textbox', { name: 'Treść' });
  }

  async open(hash = '') {
    // A change of the hash alone does not load the page again.
    await this.page.goto('about:blank');
    await this.page.goto(`/${hash}`);
  }

  hash = () => this.frame.locator('body').evaluate(() => location.hash);

  /**
   * Types into a search until what it should bring is there. An index of the search follows a save a moment later,
   * and the panel asks only after the text has settled, hence the pause after clearing it.
   */
  async searchUntil(box: Locator, text: string, found: () => Promise<void>) {
    await expect(async () => {
      await box.fill('');
      await this.page.waitForTimeout(500);
      await box.fill(text);
      await found();
    }).toPass();
  }

  button = (name: string) => this.frame.getByRole('button', { name, exact: true });

  /** A choice in the bar over a version. */
  inBar = (name: string) => this.frame.locator('.bar').getByRole('button', { name, exact: true });

  get question() {
    return this.frame.getByRole('alertdialog');
  }

  async goTo(screen: 'Materiały' | 'Kursy' | 'Media' | 'Słowniki') {
    // An editor shows only the way back to its list; the rest of the navigation is one step further.
    const back = this.frame.locator('.bar a.p-button-text');
    if (await back.isVisible()) {
      const list = (await back.textContent())?.trim();
      await back.click();
      if (list === screen) return;
    }
    await this.frame.getByRole('navigation').first().getByRole('link', { name: screen, exact: true }).click();
  }

  async create(button: 'Nowy materiał' | 'Nowy kurs', title: string) {
    await this.button(button).click();
    await this.button('Utwórz').click();
    await this.title.fill(title);
  }

  /** Fills in what a version needs to be published. */
  async writeMaterial(title: string) {
    await this.create('Nowy materiał', title);
    await this.text.click();
    await this.page.keyboard.type('Treść.');
    await this.frame.getByRole('checkbox', { name: 'Użytkownicy Mental' }).check();
    await this.frame.getByRole('checkbox', { name: 'Po przewinięciu tekstu' }).check();
  }

  async save() {
    await this.title.press('Control+s');
    await this.expectSaved();
  }

  async expectSaved() {
    await expect(this.frame.locator('.bar .state')).toContainText(/Zapisano \d/);
  }

  /** Takes a step from the bar and confirms it. */
  async act(action: string, confirm = action, comment = '') {
    await this.inBar(action).click();
    if (comment) await this.question.getByRole('textbox').fill(comment);
    await this.answer(confirm);
    await expect(this.question).toBeHidden();
  }

  async publish() {
    await this.act('Opublikuj');
    await this.expectState('Opublikowane');
  }

  /** Answers the question of the panel. */
  async answer(action: string) {
    await this.question.getByRole('button', { name: action, exact: true }).click();
  }

  async expectState(name: string) {
    await expect(this.frame.locator('.bar .state .badge')).toHaveText(name);
  }

  async insert(element: string) {
    await this.button('Wstaw').click();
    await this.frame.getByRole('group', { name: 'Wstaw', exact: true }).getByRole('button', { name: element, exact: true }).click();
  }

  async openMore(section: string) {
    await this.frame.locator('summary', { hasText: section }).click();
  }
}

async function removeAll(request: APIRequestContext, paths: string[]) {
  const { accessToken } = await (await request.get(`${API}/dev/token?userType=admin`)).json();
  // A course goes before its lessons, a material before its files.
  const order = ['/courses/', '/contents/', '/tags/', '/persons/', '/terms/', '/media/'];
  const rank = (path: string) => order.findIndex(part => path.includes(part));
  for (const path of paths.sort((one, other) => rank(one) - rank(other))) {
    const response = await request.delete(API + path, { headers: { Authorization: `Bearer ${accessToken}` } });
    expect([204, 404], `${path}: ${response.status()}`).toContain(response.status());
    // A deleted file only goes into the bin; from there it goes for good.
    if (path.startsWith('/v1/media/')) await request.delete(`${API}/v1/media/bin/${path.split('/').pop()}`, { headers: { Authorization: `Bearer ${accessToken}` } });
  }
}

/** `panel` is the panel in a page; `name` makes names unique; everything created in any page of the test is deleted afterwards. */
export const test = base.extend<{ panel: Panel; name: (text: string) => string; cleanup: void }>({
  cleanup: [
    async ({ context, request }, use) => {
      const created: Promise<string>[] = [];
      context.on('response', response => {
        const path = new URL(response.url()).pathname;
        if (response.request().method() === 'PUT' && response.status() === 201 && /\/(tags|terms|persons)\//.test(path)) created.push(Promise.resolve(path));
        if (response.request().method() !== 'POST' || !response.ok()) return;
        if ([`${EDITORIAL}/contents`, `${EDITORIAL}/courses`].includes(path)) created.push(response.json().then(body => `${path}/${body.id}`));
        if (path.endsWith('/duplicate')) created.push(response.json().then(body => (body.courseId ? `${EDITORIAL}/courses/${body.courseId}` : `${EDITORIAL}/contents/${body.contentId}`)));
        if (path === '/v1/media') created.push(response.json().then(body => `${path}/${body.code}`));
      });
      await use();
      await removeAll(request, await Promise.all(created));
    },
    { auto: true },
  ],
  panel: async ({ page }, use) => {
    const problems: string[] = [];
    page.on('pageerror', error => problems.push(error.message));
    await use(new Panel(page));
    expect(problems).toEqual([]);
  },
  name: async ({}, use, info) => {
    await use(text => `Smoke ${info.testId.slice(-6)}: ${text}`);
  },
});

export { expect };

export const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAoAAAAKCAIAAAACUFjqAAAAEklEQVR4nGNgaGjAg0alG7BJAwCsSGQB/q7wFAAAAABJRU5ErkJggg==', 'base64');

/** The same file with a length of its own, so that the panel does not take it for one that is already there. */
/** A picture of one colour that no other file is the same as; unlike `unique` it is a correct file to the last byte. */
export function picture(width: number, height: number): Buffer {
  const chunk = (type: string, data: Buffer) => {
    const body = Buffer.concat([Buffer.from(type), data]);
    const sizes = Buffer.alloc(8);
    sizes.writeUInt32BE(data.length, 0);
    sizes.writeUInt32BE(crc32(body), 4);
    return Buffer.concat([sizes.subarray(0, 4), body, sizes.subarray(4)]);
  };
  const header = Buffer.alloc(13);
  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  header.set([8, 2, 0, 0, 0], 8);
  const row = Buffer.concat([Buffer.from([0]), Buffer.alloc(width * 3, 150)]);
  const pixels = deflateSync(Buffer.concat(Array.from({ length: height }, () => row)));
  const note = Buffer.from(`Comment\0${'x'.repeat(1 + Math.floor(Math.random() * 50_000))}`, 'latin1');
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', header), chunk('tEXt', note), chunk('IDAT', pixels), chunk('IEND', Buffer.alloc(0))]);
}

export const unique = (file: Buffer) => Buffer.concat([file, Buffer.alloc(1 + Math.floor(Math.random() * 50_000))]);

/** A tenth of a second of silence. */
export const WAV = (() => {
  const samples = 800;
  const file = Buffer.alloc(44 + samples, 0x80);
  file.write('RIFF', 0);
  file.writeUInt32LE(36 + samples, 4);
  file.write('WAVEfmt ', 8);
  file.writeUInt32LE(16, 16);
  file.writeUInt16LE(1, 20);
  file.writeUInt16LE(1, 22);
  file.writeUInt32LE(8000, 24);
  file.writeUInt32LE(8000, 28);
  file.writeUInt16LE(1, 32);
  file.writeUInt16LE(8, 34);
  file.write('data', 36);
  file.writeUInt32LE(samples, 40);
  return file;
})();
