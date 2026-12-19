import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { fakeApi } from '../fake-api.fixture';
import { ContentEditor } from './content-editor';
import { SAMPLE_JSON, SAMPLE_MARKDOWN } from './sample.fixture';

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
    const button = buttons().find(one => one.textContent?.trim() === label || one.getAttribute('aria-label') === label);
    if (!button) throw new Error(`Brak przycisku ${label}`);
    button.click();
    await fixture.whenStable();
  }

  async function insert(label: string) {
    await press('+ Wstaw');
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
    await press('Cofnij');
    expect(editor.changed()).toBe(false);
  });

  it('moves the block with the cursor and keeps the cursor in it', async () => {
    const block = (text: string) => ({ type: 'paragraph', spans: [{ text }] });
    const editor = await open(JSON.stringify({ schemaVersion: 1, blocks: [block('A'), { type: 'divider' }, block('Dłuższy')] }));
    editor.editor()!.commands.setTextSelection(1);
    await press('Przesuń blok w dół');
    expect(markdown()).toBe('---\n\nA\n\nDłuższy\n');
    await press('Przesuń blok w dół');
    await press('Przesuń blok w dół');
    expect(markdown()).toBe('---\n\nDłuższy\n\nA\n');
    await press('Przesuń blok w górę');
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
    for (const label of ['Ramka', 'Cytat z autorem', 'Liczba', 'Wnioski', 'Kroki', 'Lista do odhaczania', 'Rozwijany fragment', 'Pytania i odpowiedzi', 'Tabela', 'Linia', 'Karta linku', 'Quiz, ćwiczenie, test'])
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
    expect(panel.querySelector('h3')?.textContent).toBe('Liczba');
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

  it('opens the settings of a frame when the cursor enters it, and leaves the tab alone inside it', async () => {
    const component = await open('{"schemaVersion":1,"blocks":[{"type":"paragraph","spans":[{"text":"A"}]}]}');
    await insert('Ramka');
    const editor = component.editor()!;
    editor.commands.insertContent('Tekst ramki');
    const inside = editor.state.selection.from;
    editor.commands.setTextSelection(1);
    component.tab.set('material');
    editor.commands.setTextSelection(inside);
    expect(component.tab()).toBe('element');
    component.tab.set('material');
    editor.commands.setTextSelection(inside - 2);
    expect(component.tab()).toBe('material');
  });

  it('has no checklist and no sources in the description of a course', async () => {
    await open(EMPTY, true);
    await press('+ Wstaw');
    const labels = buttons().map(one => one.textContent?.trim());
    expect(labels).not.toContain('Lista do odhaczania');
    expect(labels).not.toContain('Źródło');
  });
});
