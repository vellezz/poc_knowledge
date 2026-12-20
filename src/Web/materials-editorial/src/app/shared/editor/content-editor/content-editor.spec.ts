import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { fakeApi, wordsOn } from '../../../testing/fake-api.fixture';
import { ContentEditor } from './content-editor';
import { SAMPLE_JSON, SAMPLE_MARKDOWN } from '../sample.fixture';

const EMPTY = '{"schemaVersion":1,"blocks":[]}';

describe('editor of a body', () => {
  let fixture: ComponentFixture<ContentEditor>;

  beforeEach(() => void fakeApi({}));
  afterEach(() => vi.unstubAllGlobals());

  async function open(bodyJson: string, course = false) {
    fixture = TestBed.createComponent(ContentEditor);
    fixture.componentRef.setInput('body', { bodyJson });
    fixture.componentRef.setInput('course', course);
    await fixture.whenStable();
    return fixture.componentInstance;
  }

  const markdown = () => fixture.componentInstance.written().markdown;
  const buttons = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')];

  async function press(label: string) {
    const button = buttons().find(one => wordsOn(one) === label);
    if (!button) throw new Error(`Brak przycisku ${label}`);
    button.click();
    await fixture.whenStable();
  }

  async function key(key: string, modifiers: Partial<KeyboardEventInit> = {}) {
    (fixture.nativeElement as HTMLElement).querySelector('.tiptap')!.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...modifiers }));
    await fixture.whenStable();
  }

  const panel = () => (fixture.nativeElement as HTMLElement).querySelector('app-element-panel');

  async function insert(label: string) {
    await press('Wstaw');
    await press(label);
  }

  it('shows the sample of the specification without changing anything in it', async () => {
    const editor = await open(SAMPLE_JSON);
    expect(markdown()).toBe(SAMPLE_MARKDOWN.replaceAll('    - ', '  - '));
    expect(editor.changed()).toBe(false);
  });

  it('knows about a change, and that undoing it leaves nothing to save', async () => {
    const editor = await open(SAMPLE_JSON);
    editor.editor()!.commands.insertContentAt(1, 'X');
    expect(editor.changed()).toBe(true);
    await fixture.whenStable();
    await press('Cofnij');
    expect(editor.changed()).toBe(false);
  });

  it('moves the block with the cursor and keeps the cursor in it', async () => {
    const block = (text: string) => ({ type: 'paragraph', spans: [{ text }] });
    const editor = await open(JSON.stringify({ schemaVersion: 1, blocks: [block('A'), { type: 'divider' }, block('Dłuższy')] }));
    editor.editor()!.commands.setTextSelection(1);
    await key('ArrowDown', { altKey: true });
    expect(markdown()).toBe('---\n\nA\n\nDłuższy\n');
    await key('ArrowDown', { altKey: true });
    await key('ArrowDown', { altKey: true });
    expect(markdown()).toBe('---\n\nDłuższy\n\nA\n');
    await key('ArrowUp', { altKey: true });
    editor.editor()!.commands.insertContent('X');
    expect(markdown()).toBe('---\n\nXA\n\nDłuższy\n');
  });

  it('keeps the addresses and headings of a pasted page and says what it left out', async () => {
    const editor = await open(EMPTY);
    editor.editor()!.view.pasteHTML(
      '<h1>Sen</h1><h2>Pora</h2><p><a href="https://x.pl/a">link</a> <a href="http://y.pl">stary</a></p><p><img src="file:///a.png"></p>',
      new Event('paste') as ClipboardEvent,
    );
    await fixture.whenStable();
    expect(markdown()).toMatch(/^## Sen.*\n\n### Pora.*\n\n\[link\]\(https:\/\/x\.pl\/a\) stary\n/);
    const note = (fixture.nativeElement as HTMLElement).querySelector('.losses')!.textContent;
    expect(note).toContain('Obrazy (1)');
    expect(note).toContain('Linki bez https (1)');
    editor.editor()!.view.pasteHTML('<h2>Dalej</h2>', new Event('paste') as ClipboardEvent);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).querySelector('.losses')).toBeNull();
  });

  it('refuses a body with an unknown element', async () => {
    const editor = await open('{"schemaVersion":1,"blocks":[{"type":"hologram"}]}');
    expect(editor.refusal()).toBeTruthy();
    expect(editor.changed()).toBe(false);
    expect((fixture.nativeElement as HTMLElement).querySelector('[role=alert]')).not.toBeNull();
  });

  it('inserts every element that needs no choice from a list', async () => {
    await open(EMPTY);
    for (const label of ['Ramka', 'Cytat', 'Liczba', 'Wnioski', 'Kroki', 'Lista do odhaczania', 'Rozwijany fragment', 'Pytania i odpowiedzi', 'Tabela', 'Linia', 'Karta linku', 'Quiz, ćwiczenie, test'])
      await insert(label);
    const types = fixture.componentInstance.editor()!.getJSON().content!.map(node => node.type);
    for (const type of ['callout', 'quote', 'stat', 'takeaways', 'steps', 'checklist', 'expandable', 'faq', 'table', 'horizontalRule', 'linkCard', 'embed']) expect(types).toContain(type);
    const ids = [...markdown().matchAll(/\{#(\w+)/g)].map(match => match[1]);
    expect(new Set(ids).size).toBe(ids.length);
  });

  it('puts an element in place of an empty paragraph and opens its settings', async () => {
    await open(EMPTY);
    await insert('Liczba');
    const panel = (fixture.nativeElement as HTMLElement).querySelector('app-element-panel')!;
    expect(panel.querySelector('h2')?.textContent).toBe('Liczba');
    const [value, label] = [...panel.querySelectorAll('input')];
    value.value = '7–9 h';
    value.dispatchEvent(new Event('input'));
    label.value = 'snu na dobę';
    label.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(markdown()).toMatch(/^:::stat\{.*value="7–9 h".*\}/);
    expect(markdown()).toContain('snu na dobę');
  });

  it('wraps the selected text in a frame', async () => {
    const editor = await open('{"schemaVersion":1,"blocks":[{"type":"paragraph","spans":[{"text":"Ważne."}]}]}');
    editor.editor()!.commands.selectAll();
    await insert('Ramka');
    expect(markdown()).toMatch(/^:::callout\{[^\n]*\}\nWażne\.\n:::/);
  });

  it('shows the settings of a frame when the cursor enters it, until they are closed', async () => {
    const component = await open('{"schemaVersion":1,"blocks":[{"type":"paragraph","spans":[{"text":"A"}]}]}');
    await insert('Ramka');
    const editor = component.editor()!;
    editor.commands.insertContent('Tekst ramki');
    const inside = editor.state.selection.from;
    const go = async (pos: number) => {
      editor.commands.setTextSelection(pos);
      await fixture.whenStable();
    };
    await go(1);
    expect(panel()).toBeNull();
    await go(inside);
    expect(panel()).not.toBeNull();
    await press('Ustawienia materiału');
    await go(inside - 2);
    expect(panel()).toBeNull();
    await go(1);
    await go(inside);
    expect(panel()).not.toBeNull();
  });

  it('inserts with a slash what the typed letters find', async () => {
    const component = await open(EMPTY);
    component.editor()!.commands.insertContent('/tab');
    await fixture.whenStable();
    const found = [...(fixture.nativeElement as HTMLElement).querySelectorAll('app-insert-menu button')].map(wordsOn);
    expect(found).toEqual(['Tabela']);
    await key('Enter');
    await fixture.whenStable();
    expect(component.editor()!.getJSON().content![0].type).toBe('table');
    expect(markdown()).not.toContain('/tab');
  });

  it('leaves a slash alone after the menu was closed', async () => {
    const component = await open(EMPTY);
    component.editor()!.commands.insertContent('i/lub /ra');
    await key('Escape');
    component.editor()!.commands.insertContent('m');
    await fixture.whenStable();
    await key('Enter');
    expect(component.editor()!.getJSON().content!.some(node => node.type === 'callout')).toBe(false);
  });

  it('duplicates a block and gives the copy its own id', async () => {
    const component = await open('{"schemaVersion":1,"blocks":[{"type":"heading","level":2,"id":"sen","text":"Sen"}]}');
    component.editor()!.commands.setTextSelection(2);
    await key('d', { ctrlKey: true });
    const ids = [...markdown().matchAll(/^## Sen \{#([\w-]+)\}/gm)].map(match => match[1]);
    expect(ids).toHaveLength(2);
    expect(ids[0]).toBe('sen');
    expect(ids[1]).not.toBe('sen');
  });

  it('says which links lead to a place that is gone and which pictures nobody described', async () => {
    const link = { text: 'niżej', link: { kind: 'place', target: 'nie-ma' } };
    const component = await open(
      JSON.stringify({ schemaVersion: 1, blocks: [{ type: 'paragraph', spans: [link] }, { type: 'image', media: '3id2LcOoG1ViorLJ4Yiby0', alt: '', caption: '' }] }),
    );
    expect(component.broken()).toHaveLength(1);
    expect(component.undescribed()).toHaveLength(1);
  });

  it('puts pictures chosen from the library into a gallery', async () => {
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
    const file = (code: string) => ({ code, kind: 'image', status: 'ready', originalFileName: `${code}.jpg`, sizeBytes: 1, altLanguages: [] });
    const detail = (code: string) => ({ ...file(code), texts: [{ language: 'pl', alt: `Opis ${code}`, caption: '' }] });
    fakeApi({ 'GET /v1/media': { items: [file('A'), file('B')] }, 'GET /v1/media/A': detail('A'), 'GET /v1/media/B': detail('B') });
    const component = await open(EMPTY);
    await insert('Galeria');
    const settle = async () => {
      for (let round = 0; round < 5; round++) await new Promise(resolve => setTimeout(resolve)).then(() => fixture.whenStable());
    };
    await settle();
    for (const tile of (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('.tile')) tile.click();
    await fixture.whenStable();
    await press('Dodaj zaznaczone (2)');
    await settle();
    expect(component.editor()!.getJSON().content![0].attrs!['images']).toEqual([
      { media: 'A', alt: 'Opis A', caption: '' },
      { media: 'B', alt: 'Opis B', caption: '' },
    ]);
    expect((fixture.nativeElement as HTMLElement).querySelector('app-media-library')).toBeNull();
  });

  it('has no checklist and no sources in the description of a course', async () => {
    await open(EMPTY, true);
    await press('Wstaw');
    const labels = buttons().map(wordsOn);
    expect(labels).not.toContain('Lista do odhaczania');
    expect(labels).not.toContain('Źródło');
  });
});
