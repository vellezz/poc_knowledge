import { Component, computed, effect, ElementRef, inject, input, model, signal, untracked, viewChild } from '@angular/core';
import { Editor, type JSONContent } from '@tiptap/core';
import { NodeSelection, TextSelection } from '@tiptap/pm/state';
import { Api, ok } from '../core/api';
import { titleOf } from '../core/labels';
import { ContentPicker } from '../materials/content-picker';
import { MediaPicker } from '../media/media-picker';
import { MediaPreviews } from '../media/media-previews';
import type { Owner } from '../media/media-upload';
import type { DocNode, LinkKind } from './body';
import { ElementPanel } from './element-panel';
import { LinkDialog, type SourceRef } from './link-dialog';
import { type ElementAt, elementAt, extensions, type GalleryImage } from './nodes';
import { fitPasted } from './paste';
import { readBody } from './read-body';
import { writeMarkdown } from './write-markdown';

const STYLES = [
  { value: 'paragraph', label: 'Tekst' },
  { value: '2', label: 'Nagłówek 1' },
  { value: '3', label: 'Nagłówek 2' },
  { value: '4', label: 'Nagłówek 3' },
  { value: '5', label: 'Nagłówek 4' },
];

const PALETTE = [
  {
    group: 'Media',
    items: [
      { name: 'image', label: 'Obraz' },
      { name: 'gallery', label: 'Galeria' },
      { name: 'video', label: 'Wideo' },
      { name: 'audio', label: 'Audio' },
      { name: 'attachment', label: 'Załącznik' },
    ],
  },
  {
    group: 'Wyróżnienia',
    items: [
      { name: 'callout', label: 'Ramka' },
      { name: 'blockquote', label: 'Cytat' },
      { name: 'quote', label: 'Cytat z autorem' },
      { name: 'stat', label: 'Liczba' },
      { name: 'takeaways', label: 'Wnioski' },
    ],
  },
  {
    group: 'Układ',
    items: [
      { name: 'steps', label: 'Kroki' },
      { name: 'checklist', label: 'Lista do odhaczania' },
      { name: 'expandable', label: 'Rozwijany fragment' },
      { name: 'faq', label: 'Pytania i odpowiedzi' },
      { name: 'table', label: 'Tabela' },
      { name: 'horizontalRule', label: 'Linia' },
    ],
  },
  {
    group: 'Powiązania',
    items: [
      { name: 'content', label: 'Inny materiał' },
      { name: 'linkCard', label: 'Karta linku' },
      { name: 'embed', label: 'Quiz, ćwiczenie, test' },
    ],
  },
];

export interface EditorTab {
  id: string;
  label: string;
}

/** The editor of a body: toolbar, page, and a side panel whose other tabs come from the screen that uses it. */
@Component({
  selector: 'app-content-editor',
  imports: [ElementPanel, MediaPicker, ContentPicker, LinkDialog],
  templateUrl: './content-editor.html',
  host: { '(keydown.escape)': 'menu.set(false)', '[class.previewing]': 'preview()' },
})
export class ContentEditor {
  /** The stored body; another value replaces what is being edited. */
  readonly body = input.required<{ bodyJson: string }>();
  readonly editable = input(true);
  /** Shows the text as on a phone of the reader, with nothing to edit. */
  readonly preview = input(false);
  readonly title = input('');
  readonly summary = input('');
  readonly language = input('pl');
  readonly owner = input<Owner>(null);
  readonly sources = input<readonly SourceRef[]>([]);
  /** The description of a course has no sources and no checklist. */
  readonly course = input(false);
  readonly tabs = input<readonly EditorTab[]>([]);
  readonly tab = model('element');

  private readonly api = inject(Api);
  private readonly previews = inject(MediaPreviews);
  private readonly page = viewChild.required<ElementRef<HTMLElement>>('page');
  private readonly mediaPicker = viewChild.required(MediaPicker);
  private readonly contentPicker = viewChild.required(ContentPicker);
  private readonly linkDialog = viewChild.required(LinkDialog);

  readonly editor = signal<Editor | null>(null);
  private readonly changes = signal(0);
  private readonly document = signal<DocNode | null>(null);
  private readonly stored = signal('');

  /** Why the body cannot be edited here, if it cannot. */
  readonly refusal = signal<string | null>(null);
  readonly written = computed(() => writeMarkdown(this.document() ?? { type: 'doc' }));
  readonly changed = computed(() => !!this.document() && this.written().markdown !== this.stored());

  /** Quizzes in the text. */
  readonly quizCodes = computed(() =>
    (this.document()?.content ?? []).filter(node => node.type === 'embed' && node.attrs?.['kind'] === 'quiz').map(node => String(node.attrs?.['code'])).filter(Boolean),
  );

  protected readonly styles = STYLES;
  protected readonly palette = computed(() =>
    PALETTE.map(({ group, items }) => ({ group, items: items.filter(item => !this.course() || item.name !== 'checklist') })),
  );
  protected readonly menu = signal(false);
  /** What the last paste left out. */
  protected readonly losses = signal('');
  protected readonly allTabs = computed(() => [{ id: 'element', label: 'Element' }, ...this.tabs()]);

  protected readonly element = computed(() => this.read(editor => elementAt(editor), null));
  protected readonly style = computed(() => this.read(editor => String(editor.getAttributes('heading')['level'] ?? 'paragraph'), 'paragraph'));
  protected readonly words = computed(() => this.read(editor => editor.getText().split(/\s+/).filter(Boolean).length, 0));

  constructor() {
    // The editor is an object outside Angular: it lives as long as its body and its place on the page.
    effect(onCleanup => {
      const { bodyJson } = this.body();
      const element = this.page().nativeElement;
      const editor = untracked(() => this.create(bodyJson, element));
      onCleanup(() => editor?.destroy());
    });
    effect(() => this.editor()?.setEditable(this.editable() && !this.preview(), false));
  }

  /** The given markdown is what the service has. */
  markStored(markdown: string): void {
    this.stored.set(markdown);
  }

  /** Puts the cursor at the end of the text. */
  focus(): void {
    this.editor()?.commands.focus('end');
  }

  /** Goes to the element written at the given line of the markdown. */
  showLine(line: number): void {
    const editor = this.editor();
    if (!editor) return;
    const index = this.written().lines.findLastIndex(start => start !== null && start <= line);
    if (index < 0) return;
    let pos = 0;
    for (let at = 0; at < index; at++) pos += editor.state.doc.child(at).nodeSize;
    const { doc, tr } = editor.state;
    const node = doc.child(index);
    editor.view.dispatch(tr.setSelection(node.isAtom ? NodeSelection.create(doc, pos) : TextSelection.near(doc.resolve(pos + 1))));
    (editor.view.nodeDOM(pos) as HTMLElement | null)?.scrollIntoView?.({ block: 'center' });
    editor.view.focus();
  }

  private create(body: string, element: HTMLElement): Editor | null {
    let content: DocNode;
    try {
      content = readBody(body);
    } catch (error) {
      this.refusal.set(error instanceof Error ? error.message : String(error));
      this.editor.set(null);
      this.document.set(null);
      return null;
    }
    this.refusal.set(null);
    this.losses.set('');
    let last: ElementAt | null = null;
    const editor = new Editor({
      element,
      content: content as JSONContent,
      editable: this.editable(),
      extensions: extensions({ preview: (code, kind) => this.previews.get(code, kind), contentTitle: id => this.titleOfContent(id) }),
      editorProps: {
        attributes: { 'aria-label': 'Treść', role: 'textbox', 'aria-multiline': 'true' },
        transformPastedHTML: source => {
          const { html, losses } = fitPasted(source);
          this.losses.set(losses);
          return html;
        },
      },
      onUpdate: ({ editor }) => this.document.set(editor.getJSON() as DocNode),
      onTransaction: () => this.changes.update(count => count + 1),
      onSelectionUpdate: ({ editor }) => {
        const entered = elementAt(editor);
        if (entered && (entered.pos !== last?.pos || entered.name !== last.name)) this.tab.set('element');
        last = entered;
      },
    });
    this.document.set(editor.getJSON() as DocNode);
    this.stored.set(this.written().markdown);
    this.editor.set(editor);
    return editor;
  }

  private read<T>(from: (editor: Editor) => T, otherwise: T): T {
    this.changes();
    const editor = this.editor();
    return editor && !editor.isDestroyed ? from(editor) : otherwise;
  }

  protected active = (mark: string) => this.read(editor => editor.isActive(mark), false);

  /** A click on a button must not take the cursor out of the text; a list of options needs the click. */
  protected keepSelection(event: Event): void {
    if (!(event.target instanceof HTMLSelectElement)) event.preventDefault();
  }

  protected setStyle(value: string): void {
    const chain = this.editor()?.chain().focus();
    if (value === 'paragraph') chain?.setNode('paragraph').run();
    else chain?.setNode('heading', { level: Number(value) }).run();
  }

  protected run(command: 'undo' | 'redo' | 'toggleBold' | 'toggleItalic' | 'toggleBulletList' | 'toggleOrderedList'): void {
    this.editor()?.chain().focus()[command]().run();
  }

  /** Puts the block with the cursor one place higher or lower. */
  protected move(step: -1 | 1): void {
    const editor = this.editor();
    if (!editor) return;
    const { doc, selection, tr } = editor.state;
    const index = selection.$from.index(0);
    const other = index + step;
    if (other < 0 || other >= doc.childCount) return;
    let start = 0;
    for (let at = 0; at < index; at++) start += doc.child(at).nodeSize;
    const block = doc.child(index);
    const target = step < 0 ? start - doc.child(other).nodeSize : start + doc.child(other).nodeSize;
    tr.delete(start, start + block.nodeSize).insert(target, block);
    const moved = target - start;
    tr.setSelection(
      selection instanceof NodeSelection
        ? NodeSelection.create(tr.doc, selection.from + moved)
        : TextSelection.create(tr.doc, selection.anchor + moved, selection.head + moved),
    );
    editor.view.dispatch(tr);
    (editor.view.nodeDOM(target) as HTMLElement | null)?.scrollIntoView?.({ block: 'nearest' });
    editor.view.focus();
  }

  protected async insert(name: string): Promise<void> {
    this.menu.set(false);
    const editor = this.editor();
    if (!editor) return;
    switch (name) {
      case 'image':
      case 'video':
      case 'audio':
      case 'attachment':
        return this.insertMedia(editor, name);
      case 'gallery':
        return this.insertGallery(editor);
      case 'content':
        return this.insertContentCard(editor);
      case 'blockquote':
        editor.chain().focus().toggleBlockquote().run();
        return;
      case 'callout':
      case 'expandable':
      case 'quote':
        return this.wrap(editor, name, name === 'callout' ? { variant: 'info' } : {});
      case 'steps':
        return this.wrapList(editor, 'steps', 'orderedList');
      case 'takeaways':
        return this.wrapList(editor, 'takeaways', 'bulletList');
      case 'table':
        return this.put(editor, { type: 'table', content: [tableRow('tableHeader'), tableRow('tableCell'), tableRow('tableCell')] });
      case 'checklist':
        return this.put(editor, { type: 'checklist', content: [{ type: 'checkItem' }] });
      case 'faq':
        return this.put(editor, { type: 'faq', content: [{ type: 'faqItem', content: [{ type: 'faqQuestion' }, { type: 'paragraph' }] }] });
      case 'embed':
        return this.put(editor, { type: 'embed', attrs: { kind: 'quiz' } });
      default:
        return this.put(editor, { type: name });
    }
  }

  protected async link(kind: LinkKind): Promise<void> {
    const editor = this.editor();
    if (!editor) return;
    const current = editor.getAttributes('link') as { kind?: LinkKind; target?: string };
    const picked = await this.linkDialog().pick(kind, current.kind === 'url' ? current.target : '');
    if (!picked) return;
    const attrs = { kind: picked.kind, target: picked.target };
    if (editor.isActive('link')) editor.chain().focus().extendMarkRange('link').setMark('link', attrs).run();
    else if (editor.state.selection.empty) editor.chain().focus().insertContent({ type: 'text', text: picked.text, marks: [{ type: 'link', attrs }] }).run();
    else editor.chain().focus().setMark('link', attrs).run();
  }

  protected unlink(): void {
    this.editor()?.chain().focus().extendMarkRange('link').unsetMark('link').run();
  }

  /** A file for the element in the side panel. */
  protected async pickMedia(kind: string): Promise<void> {
    const editor = this.editor();
    const element = this.element();
    if (!editor || !element) return;
    const picked = await this.mediaPicker().pick(kind);
    if (!picked) return;
    const { attrs } = element.node;
    const { tr } = editor.state;
    if (element.name === 'gallery') {
      tr.setNodeAttribute(element.pos, 'images', [
        ...(attrs['images'] as GalleryImage[]),
        { media: picked.code, alt: picked.alt, caption: picked.caption },
      ]);
    } else {
      tr.setNodeAttribute(element.pos, 'media', picked.code);
      if (kind === 'image') tr.setNodeAttribute(element.pos, 'alt', picked.alt || attrs['alt']);
    }
    editor.view.dispatch(tr);
  }

  protected async pickContent(): Promise<void> {
    const editor = this.editor();
    const element = this.element();
    const content = await this.contentPicker().pick();
    if (editor && element && content) editor.view.dispatch(editor.state.tr.setNodeAttribute(element.pos, 'code', content.id));
  }

  private async insertMedia(editor: Editor, kind: string): Promise<void> {
    const picked = await this.mediaPicker().pick(kind);
    if (!picked) return;
    const texts =
      kind === 'image'
        ? { alt: picked.alt, caption: picked.caption }
        : kind === 'attachment'
          ? { label: picked.caption || picked.name }
          : { title: picked.caption };
    this.put(editor, { type: kind, attrs: { media: picked.code, ...texts } });
  }

  private async insertGallery(editor: Editor): Promise<void> {
    const picked = await this.mediaPicker().pick('image');
    if (picked) this.put(editor, { type: 'gallery', attrs: { images: [{ media: picked.code, alt: picked.alt, caption: picked.caption }] } });
  }

  private async insertContentCard(editor: Editor): Promise<void> {
    const content = await this.contentPicker().pick();
    if (content) this.put(editor, { type: 'content', attrs: { code: content.id } });
  }

  /** Puts an element in place of an empty paragraph, or under the block that holds the cursor. A picture may go into a step. */
  private put(editor: Editor, content: JSONContent): void {
    const { $from, to } = editor.state.selection;
    if (content.type === 'image' && editor.isActive('steps') && $from.depth > 2) {
      editor.chain().insertContentAt($from.after($from.depth), content).focus().run();
      return;
    }
    const top = $from.depth ? $from.node(1) : null;
    const replaces = top?.type.name === 'paragraph' && top.content.size === 0;
    const after = top ? $from.after(1) : to;
    const start = replaces ? $from.before(1) : after;
    editor.chain().insertContentAt(replaces ? { from: start, to: after } : after, content).run();
    if (editor.state.doc.nodeAt(start)?.isAtom) editor.chain().setNodeSelection(start).run();
    else editor.chain().focus(start + 1).run();
    this.tab.set('element');
  }

  private wrap(editor: Editor, name: string, attrs: Record<string, string>): void {
    const wrapped = !editor.state.selection.empty && editor.chain().focus().wrapIn(name, attrs).run();
    if (wrapped) this.tab.set('element');
    else this.put(editor, { type: name, attrs, content: [{ type: 'paragraph' }] });
  }

  private wrapList(editor: Editor, name: string, list: 'orderedList' | 'bulletList'): void {
    if (!editor.state.selection.empty) {
      if (!editor.isActive(list)) editor.chain().toggleList(list, 'listItem').run();
      const { $from } = editor.state.selection;
      if ($from.depth && $from.node(1).type.name === list) {
        const content = [$from.node(1).toJSON() as JSONContent];
        editor.chain().insertContentAt({ from: $from.before(1), to: $from.after(1) }, { type: name, content }).focus().run();
        this.tab.set('element');
        return;
      }
    }
    this.put(editor, { type: name, content: [{ type: list, content: [{ type: 'listItem', content: [{ type: 'paragraph' }] }] }] });
  }

  private async titleOfContent(id: string): Promise<string> {
    return titleOf((await ok(this.api.get('/v1/materials/editorial/contents/{id}', { params: { path: { id } } }))).versions);
  }
}

const tableRow = (cell: 'tableHeader' | 'tableCell'): JSONContent => ({
  type: 'tableRow',
  content: [0, 1].map(() => ({ type: cell, content: [{ type: 'paragraph' }] })),
});
