import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, input, linkedSignal, output, signal, untracked, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Editor, getMarkRange, type JSONContent } from '@tiptap/core';
import type { Node as DocumentNode } from '@tiptap/pm/model';
import { NodeSelection, TextSelection } from '@tiptap/pm/state';
import type { EditorView } from '@tiptap/pm/view';
import { ok } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { Icon } from '../../icon/icon';
import { titleOf } from '../../labels';
import { Layout } from '../../../core/layout';
import { Popup } from '../../popup/popup';
import { type Material, MaterialLibrary } from '../../../features/materials/material-library/material-library';
import { MediaLibrary, type PickedMedia } from '../../../features/media/media-library/media-library';
import { MediaPreviews } from '../../../features/media/media-previews';
import type { Owner } from '../../../features/media/media-upload';
import { BlockMenu } from '../block-menu/block-menu';
import { type BlockAt, blockAt, brokenLinks, currentBlock, duplicateBlock, moveBlock, placesOf, positionOf, reveal, select } from '../blocks';
import type { DocNode, LinkKind } from '../body';
import { ElementPanel } from '../element-panel/element-panel';
import { FindBar } from '../find-bar/find-bar';
import { type Insertion, InsertMenu } from '../insert-menu/insert-menu';
import { LinkDialog, type LinkWindow, type SourceRef } from '../link-dialog/link-dialog';
import { elementAt, extensions, type GalleryImage } from '../nodes';
import { fitPasted } from '../paste';
import { readBody } from '../read-body';
import { writeMarkdown } from '../write-markdown';
import { contentsGet } from '../../../api/generated';

const STYLES = [
  { value: 'paragraph', label: 'Zwykły tekst' },
  { value: '2', label: 'Nagłówek 1' },
  { value: '3', label: 'Nagłówek 2' },
  { value: '4', label: 'Nagłówek 3' },
  { value: '5', label: 'Nagłówek 4' },
];

const MAX_IMAGES = 10;
/** The narrowest the panel on the right gets, and the least that stays for the document. */
const MIN_SIDE = 260;
const MIN_DESK = 420;
const BUBBLE_WIDTH = 330;

interface ClickedLink {
  kind: LinkKind;
  target: string;
  from: number;
  to: number;
  label: () => string;
}

interface MediaChoice {
  kind: string;
  many: boolean;
  done: (picked: PickedMedia[]) => void;
}

/** A document with its tools: the text as the reader gets it, and on the right the settings given by the screen that uses it. */
@Component({
  selector: 'app-content-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, ElementPanel, MediaLibrary, MaterialLibrary, LinkDialog, InsertMenu, BlockMenu, FindBar, Popup, Icon],
  templateUrl: './content-editor.html',
  styleUrl: './content-editor.scss',
  host: { '(keydown.control.f)': 'openFind($event)' },
})
export class ContentEditor {
  /** The stored body; another value replaces what is being edited. */
  readonly body = input.required<{ bodyJson: string }>();
  readonly editable = input(true);
  readonly title = input('');
  readonly titleChange = output<string>();
  /** What stands over the title, and under it. */
  readonly topic = input('');
  readonly meta = input('');
  /** The application whose colours the text has. */
  readonly look = input('');
  readonly language = input('pl');
  readonly owner = input<Owner>(null);
  readonly sources = input<readonly SourceRef[]>([]);
  readonly newSource = output<SourceRef>();
  /** The description of a course has no sources and no checklist. */
  readonly course = input(false);
  /** The right side belongs to the library the screen has put there. */
  readonly beside = input(false);

  protected readonly layout = inject(Layout);
  private readonly router = inject(Router);
  private readonly dictionaries = inject(Dictionaries);
  private readonly terms = this.dictionaries.terms(() => this.language()).items;
  private readonly previews = inject(MediaPreviews);
  private readonly page = viewChild.required<ElementRef<HTMLElement>>('page');
  private readonly paper = viewChild.required<ElementRef<HTMLElement>>('paper');
  private readonly side = viewChild.required<ElementRef<HTMLElement>>('side');
  private readonly work = viewChild.required<ElementRef<HTMLElement>>('work');
  private readonly titleBox = viewChild<ElementRef<HTMLTextAreaElement>>('titleBox');
  private readonly linkDialog = viewChild.required(LinkDialog);
  protected readonly insertMenu = viewChild.required(InsertMenu);
  private readonly blockMenu = viewChild(BlockMenu);
  private readonly linkMenu = viewChild.required<Popup>('linkMenu');

  readonly editor = signal<Editor | null>(null);
  protected readonly changes = signal(0);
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
  /** Links to places that are gone, and pictures nobody has described. */
  readonly broken = computed(() => this.read(editor => brokenLinks(editor.state.doc), []));
  readonly undescribed = computed(() => this.read(editor => undescribedImages(editor.state.doc), []));
  readonly words = computed(() => this.read(editor => editor.getText().split(/\s+/).filter(Boolean).length, 0));

  protected readonly styles = STYLES;
  protected readonly finding = signal(false);
  /** What the last paste left out. */
  protected readonly losses = signal('');

  protected readonly element = computed(() => this.read(editor => elementAt(editor), null));
  private readonly entered = computed(() => (this.element() ? `${this.element()!.name} ${this.element()!.pos}` : ''));
  /** The settings of an element give way to those of the whole text until the cursor enters another element. */
  protected readonly dismissed = linkedSignal({ source: this.entered, computation: () => false });
  protected readonly shownElement = computed(() => (this.dismissed() || this.library() ? null : this.element()));
  protected readonly style = computed(() => this.read(editor => String(editor.getAttributes('heading')['level'] ?? 'paragraph'), 'paragraph'));

  protected readonly mediaChoice = signal<MediaChoice | null>(null);
  protected readonly materialChoice = signal<((picked: Material | null) => void) | null>(null);
  protected readonly library = computed(() => this.beside() || !!this.mediaChoice() || !!this.materialChoice());
  protected readonly sideShown = computed(() => this.layout.settings() || this.library());

  /** The block under the pointer. */
  protected readonly hovered = signal<number | null>(null);
  protected readonly grip = computed(() => {
    const index = this.hovered();
    if (index === null || !this.editable() || this.layout.previewing()) return null;
    return this.read(editor => {
      const block = blockAt(editor.state.doc, index);
      const dom = block && editor.view.nodeDOM(block.pos);
      return dom instanceof HTMLElement ? { top: (dom.getBoundingClientRect().top - this.page().nativeElement.getBoundingClientRect().top) / (this.zoomed() ?? 1) } : null;
    }, null);
  });
  protected readonly bubble = signal<{ left: number; top: number } | null>(null);
  protected readonly bubbleAt = computed(() =>
    this.layout.previewing() ? null : this.read(editor => (editor.state.selection instanceof TextSelection && !editor.state.selection.empty ? this.bubble() : null), null),
  );
  protected readonly clickedLink = signal<ClickedLink | null>(null);
  /** Where the insert menu was closed, so that typing on does not open it again. */
  private ignoredSlash: number | null = null;
  protected wasOpen = false;

  constructor() {
    // The editor is an object outside Angular: it lives as long as its body and its place on the page.
    effect(onCleanup => {
      const { bodyJson } = this.body();
      const element = this.page().nativeElement;
      const editor = untracked(() => this.create(bodyJson, element));
      onCleanup(() => editor?.destroy());
    });
    effect(() => this.editor()?.setEditable(this.editable() && !this.layout.previewing(), false));
  }

  /** The given markdown is what the service has. */
  markStored(markdown: string): void {
    this.stored.set(markdown);
  }

  /** Puts the cursor at the start or at the end of the text. */
  focus(where: 'start' | 'end' = 'end'): void {
    this.editor()?.commands.focus(where);
  }

  focusTitle(): void {
    this.titleBox()?.nativeElement.focus();
  }

  /** Goes to a place in the text, as those in {@link broken} and {@link undescribed}. */
  showPlace(pos: number): void {
    const editor = this.editor();
    const node = editor?.state.doc.nodeAt(pos);
    if (!editor || !node) return;
    if (node.isText) {
      editor.chain().setTextSelection({ from: pos, to: pos + node.nodeSize }).focus().scrollIntoView().run();
    } else {
      this.layout.settings.set(true);
      this.dismissed.set(false);
      select(editor, pos);
    }
  }

  /** Shows the settings of the whole text and puts the cursor in one of them. */
  showSetting(id: string): void {
    this.layout.settings.set(true);
    this.dismissed.set(true);
    // The settings may have been hidden until now.
    setTimeout(() => {
      const field = this.side().nativeElement.querySelector<HTMLElement>(`#${id}`);
      field?.closest('details')?.setAttribute('open', '');
      field?.focus();
      field?.scrollIntoView?.({ block: 'center' });
    });
  }

  /** Goes to the element written at the given line of the markdown. */
  showLine(line: number): void {
    const editor = this.editor();
    const block = editor && blockAt(editor.state.doc, this.written().lines.findLastIndex(start => start !== null && start <= line));
    if (!editor || !block) return;
    const { doc, tr } = editor.state;
    editor.view.dispatch(tr.setSelection(block.node.isAtom ? NodeSelection.create(doc, block.pos) : TextSelection.near(doc.resolve(block.pos + 1))));
    reveal(editor, block.pos, 'center');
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
    const editor = new Editor({
      element,
      content: content as JSONContent,
      editable: this.editable() && !this.layout.previewing(),
      extensions: extensions({ preview: (code, kind) => this.previews.get(code, kind), contentTitle: id => this.titleOfContent(id) }),
      editorProps: {
        attributes: { 'aria-label': 'Treść', role: 'textbox', 'aria-multiline': 'true' },
        transformPastedHTML: source => {
          const { html, losses } = fitPasted(source);
          this.losses.set(losses);
          return html;
        },
        handleKeyDown: (_, event) => this.key(event),
        handleClick: (view, pos, event) => this.clickLink(view, pos, event),
      },
      onUpdate: ({ editor }) => {
        this.document.set(editor.getJSON() as DocNode);
        this.readSlash(editor);
      },
      onTransaction: () => this.changes.update(count => count + 1),
      onSelectionUpdate: ({ editor }) => {
        if (this.insertMenu().query() !== null) this.readSlash(editor);
      },
      onBlur: () => {
        if (this.insertMenu().query() !== null) this.insertMenu().close();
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
  protected can = (command: 'undo' | 'redo') => this.read(editor => editor.can()[command](), false);

  /** A click on a button must not take the cursor out of the text; a list of options needs the click. */
  protected keepSelection(event: Event): void {
    if (!(event.target instanceof HTMLSelectElement)) event.preventDefault();
  }

  /** A title pasted with line breaks stays on one line. */
  protected rename(box: HTMLTextAreaElement): void {
    this.titleChange.emit(box.value.replace(/\s*\n\s*/g, ' '));
  }

  protected setStyle(value: string): void {
    const chain = this.editor()?.chain().focus();
    if (value === 'paragraph') chain?.setNode('paragraph').run();
    else chain?.setNode('heading', { level: Number(value) }).run();
  }

  protected run(command: 'undo' | 'redo' | 'toggleBold' | 'toggleItalic' | 'toggleBulletList' | 'toggleOrderedList'): void {
    this.editor()?.chain().focus()[command]().run();
  }

  /** The width of what stands on the right, as the user set it. */
  private readonly width = computed(() => (this.library() ? this.layout.shelfWidth : this.layout.sideWidth));
  protected readonly sideWidth = computed(() => (this.width()() ? `${this.width()()}px` : null));
  private dragging = false;

  protected grab(event: PointerEvent): void {
    this.dragging = true;
    (event.target as HTMLElement).setPointerCapture(event.pointerId);
    event.preventDefault();
  }

  protected resize(event: PointerEvent): void {
    if (this.dragging) this.widen(this.work().nativeElement.getBoundingClientRect().right - event.clientX);
  }

  protected release(event: PointerEvent): void {
    this.dragging = false;
    (event.target as HTMLElement).releasePointerCapture(event.pointerId);
  }

  protected nudge(by: number): void {
    this.widen(this.side().nativeElement.offsetWidth + by);
  }

  /** Leaves room for the document; zero gives the width back to the screen. */
  protected widen(width: number): void {
    const most = this.work().nativeElement.offsetWidth - MIN_DESK;
    this.width().set(width ? Math.round(Math.max(MIN_SIDE, Math.min(width, most))) : 0);
  }

  protected readonly zoomRange = { least: 50, most: 200, step: 10 };
  /** A preview shows a device as it is; only the sheet being written on is made bigger or smaller. */
  protected readonly zoomed = computed(() => (this.layout.previewing() || this.layout.zoom() === 100 ? null : this.layout.zoom() / 100));

  protected zoom(by: number): void {
    if (!this.zoomed()) this.layout.sheetWidth.set(this.paper().nativeElement.offsetWidth);
    this.layout.zoom.update(now => Math.max(this.zoomRange.least, Math.min(now + by, this.zoomRange.most)));
  }

  /** The remarks about the version, when the editor shows them beside its settings. */
  readonly remarks = input<{ version: string; count: number; returned: boolean } | null>(null);
  /** A version sent back with a remark opens on the remarks; what is chosen afterwards stays, also when the editor is drawn again. */
  protected readonly sideTab = computed(() => {
    const chosen = this.layout.sideTab();
    const remarks = this.remarks();
    return chosen && chosen.version === remarks?.version ? chosen.tab : remarks?.returned ? 'remarks' : 'settings';
  });

  protected showTab(tab: 'settings' | 'remarks'): void {
    const version = this.remarks()?.version;
    if (version) this.layout.sideTab.set({ version, tab });
  }

  protected toggleSide(): void {
    this.layout.settings.update(shown => !shown);
  }

  protected openFind(event: Event): void {
    if (this.refusal() || this.layout.previewing()) return;
    event.preventDefault();
    this.finding.set(true);
  }

  /** A key pressed in the text; true when it has been used. */
  private key(event: KeyboardEvent): boolean {
    const editor = this.editor();
    if (!editor || !this.editable()) return false;
    if (this.insertMenu().key(event.key)) return true;
    const block = currentBlock(editor);
    const control = event.ctrlKey || event.metaKey;
    const key = event.key.toLowerCase();
    if (event.altKey && !control && (key === 'arrowup' || key === 'arrowdown')) {
      if (block) moveBlock(editor, block, key === 'arrowup' ? -1 : 1);
    } else if (control && !event.altKey && key === 'd') {
      if (block) duplicateBlock(editor, block);
    } else if (control && !event.altKey && key === 'k') {
      void this.link('link');
    } else if (control && event.altKey && /^Digit[0-4]$/.test(event.code)) {
      const level = Number(event.code.at(-1));
      this.setStyle(level ? String(level + 1) : 'paragraph');
    } else {
      return false;
    }
    event.preventDefault();
    return true;
  }

  /** Opens the insert menu after "/" at the start of a word, and narrows it with what follows. */
  private readSlash(editor: Editor): void {
    const { $from, empty } = editor.state.selection;
    const menu = this.insertMenu();
    const before = empty && $from.parent.type.name === 'paragraph' ? $from.parent.textBetween(0, $from.parentOffset, undefined, '\ufffc') : '';
    const query = /(?:^|\s)\/([^\s/]{0,20})$/.exec(before)?.[1];
    if (query === undefined) {
      this.ignoredSlash = null;
      if (menu.query() !== null) menu.close();
      return;
    }
    const start = $from.pos - query.length - 1;
    if (this.ignoredSlash === start) return;
    const { left, top, bottom } = editor.view.coordsAtPos(start);
    menu.open(new DOMRect(left, top, 0, bottom - top), query);
  }

  protected insertMenuClosed(): void {
    const editor = this.editor();
    const query = this.insertMenu().query();
    if (editor && query !== null) this.ignoredSlash = editor.state.selection.from - query.length - 1;
    this.insertMenu().query.set(null);
  }

  protected openInsert(button: HTMLElement): void {
    if (!this.wasOpen) this.insertMenu().open(button.getBoundingClientRect());
  }

  protected hover(event: PointerEvent): void {
    const editor = this.editor();
    if (!editor || !this.editable() || this.blockMenu()?.shown() || event.buttons) return;
    let found: number | null = null;
    editor.state.doc.forEach((_, pos, index) => {
      const dom = editor.view.nodeDOM(pos);
      if (dom instanceof HTMLElement && dom.getBoundingClientRect().top <= event.clientY + 6) found = index;
    });
    this.hovered.set(found);
  }

  private hoveredBlock(): BlockAt | null {
    const editor = this.editor();
    const index = this.hovered();
    return editor && index !== null ? blockAt(editor.state.doc, index) : null;
  }

  protected insertUnder(event: Event): void {
    const editor = this.editor();
    const block = this.hoveredBlock();
    if (!editor || !block) return;
    const { doc, tr } = editor.state;
    const inside = block.node.isAtom ? NodeSelection.create(doc, block.pos) : TextSelection.near(doc.resolve(block.pos + block.node.nodeSize - 1), -1);
    editor.view.dispatch(tr.setSelection(inside));
    this.insertMenu().open((event.currentTarget as HTMLElement).getBoundingClientRect());
  }

  protected openBlock(event: Event): void {
    const index = this.hovered();
    if (index !== null) this.blockMenu()?.open(index, (event.currentTarget as HTMLElement).getBoundingClientRect());
  }

  /** The editor moves the block itself, as when an element is dragged inside the text. */
  protected drag(event: DragEvent): void {
    const editor = this.editor();
    const block = this.hoveredBlock();
    if (!editor || !block || !event.dataTransfer) return;
    const { view } = editor;
    view.dispatch(view.state.tr.setSelection(NodeSelection.create(view.state.doc, block.pos)));
    event.dataTransfer.effectAllowed = 'move';
    event.dataTransfer.setData('text/plain', block.node.textContent || ' ');
    const dom = view.nodeDOM(block.pos);
    if (dom instanceof HTMLElement) event.dataTransfer.setDragImage(dom, 0, 0);
    view.dragging = { slice: view.state.selection.content(), move: true };
  }

  protected dropped(): void {
    const view = this.editor()?.view;
    if (view) view.dragging = null;
    this.hovered.set(null);
  }

  /** Shows the tools over the selected text, once the browser has settled the selection. */
  protected showBubble(): void {
    setTimeout(() => {
      const editor = this.editor();
      if (!editor || editor.isDestroyed || !this.editable() || this.layout.previewing()) return;
      const { selection } = editor.state;
      if (!(selection instanceof TextSelection) || selection.empty) return;
      const place = editor.view.coordsAtPos(selection.from);
      const paper = this.paper().nativeElement.getBoundingClientRect();
      const scale = this.zoomed() ?? 1; // the screen measures the sheet as shown; the bubble is placed in the sheet's own scale
      this.bubble.set({ left: Math.max(0, Math.min((place.left - paper.left) / scale, paper.width / scale - BUBBLE_WIDTH)), top: (place.top - paper.top) / scale - 52 });
    });
  }

  protected async insert({ name, typed }: Insertion): Promise<void> {
    const editor = this.editor();
    if (!editor) return;
    if (typed) {
      const { from } = editor.state.selection;
      editor.commands.deleteRange({ from: from - typed, to: from });
    }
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
      case 'heading2':
      case 'heading3':
        return this.put(editor, { type: 'heading', attrs: { level: Number(name.at(-1)) } });
      case 'bulletList':
      case 'orderedList':
        return this.put(editor, { type: name, content: [{ type: 'listItem', content: [{ type: 'paragraph' }] }] });
      case 'callout':
      case 'expandable':
      case 'quote':
        return this.wrap(editor, name, name === 'callout' ? { variant: 'tip' } : {});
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

  protected async link(window: LinkWindow): Promise<void> {
    const editor = this.editor();
    if (!editor || !this.editable()) return;
    const { from, to } = editor.state.selection;
    const range = getMarkRange(editor.state.doc.resolve(from), editor.schema.marks['link']);
    if (range && window === 'link') return this.changeLink(editor, range.from, range.to);
    const picked = await this.linkDialog().pick(window, { text: editor.state.doc.textBetween(from, to, ' '), places: placesOf(editor.state.doc) });
    if (!picked) return;
    if (picked.kind === 'cite') this.cite(editor, to, picked.target, picked.text);
    else this.setLink(editor, from, to, picked.kind, picked.target, picked.text);
  }

  private async changeLink(editor: Editor, from: number, to: number): Promise<void> {
    const mark = editor.state.doc.resolve(from).nodeAfter?.marks.find(one => one.type.name === 'link');
    if (!mark) return;
    const { kind, target } = mark.attrs as { kind: LinkKind; target: string };
    const places = placesOf(editor.state.doc);
    const picked = await this.linkDialog().pick(kind === 'term' || kind === 'cite' ? kind : 'link', {
      text: editor.state.doc.textBetween(from, to, ' '),
      query: await this.searchedFor(kind, target, places).catch(() => ''),
      places,
      editing: true,
    });
    if (!picked) return;
    if (picked.kind === 'cite') {
      editor.commands.deleteRange({ from, to });
      this.cite(editor, from, picked.target, picked.text);
    } else {
      this.setLink(editor, from, to, picked.kind, picked.target, picked.text);
    }
  }

  /** What has to be typed in the link window to find the target again. */
  private async searchedFor(kind: LinkKind, target: string, places: ReturnType<typeof placesOf>): Promise<string> {
    if (kind === 'url') return target;
    if (kind === 'place') return places.find(({ id }) => id === target)?.label ?? '';
    return kind === 'content' ? this.titleOfContent(target) : '';
  }

  private setLink(editor: Editor, from: number, to: number, kind: LinkKind, target: string, text: string): void {
    const attrs = { kind, target };
    const chain = editor.chain().focus();
    if (editor.state.doc.textBetween(from, to, ' ') === text) chain.setTextSelection({ from, to }).unsetMark('link').setMark('link', attrs).setTextSelection(to).run();
    else chain.insertContentAt({ from, to }, { type: 'text', text, marks: [{ type: 'link', attrs }] }).run();
  }

  /** Puts the number of a source after the text; a source that is not on the list yet joins it. */
  private cite(editor: Editor, at: number, code: string, text: string): void {
    const codes = this.sources().map(source => source.code);
    let target = code;
    for (let number = 1; !target; number++) if (!codes.includes(`z${number}`)) target = `z${number}`;
    if (!code) this.newSource.emit({ code: target, text });
    const number = code ? codes.indexOf(code) + 1 : codes.length + 1;
    const attrs = { kind: 'cite', target };
    editor.chain().focus().insertContentAt(at, { type: 'text', text: String(number), marks: [{ type: 'link', attrs }] }).run();
  }

  private clickLink(view: EditorView, pos: number, event: MouseEvent): boolean {
    const dom = (event.target as Element | null)?.closest?.('a[data-kind]');
    const range = dom && getMarkRange(view.state.doc.resolve(pos), view.state.schema.marks['link']);
    if (!range) return false;
    const kind = dom.getAttribute('data-kind') as LinkKind;
    const target = dom.getAttribute('data-target') ?? '';
    const label = signal(kind === 'url' ? target : 'Wczytywanie…');
    this.nameOfTarget(view.state.doc, kind, target).then(name => label.set(name), () => label.set('Nie udało się sprawdzić, dokąd prowadzi.'));
    this.clickedLink.set({ kind, target, ...range, label });
    this.linkMenu().open(dom.getBoundingClientRect());
    return false;
  }

  private async nameOfTarget(doc: DocumentNode, kind: LinkKind, target: string): Promise<string> {
    switch (kind) {
      case 'place':
        return placesOf(doc).find(({ id }) => id === target)?.label ?? 'Tego miejsca nie ma już w tekście.';
      case 'content':
        return this.titleOfContent(target);
      case 'term': {
        const term = this.terms().find(({ code }) => code === target);
        return term ? `${term.name}: ${term.definition}` : 'Tego pojęcia nie ma w słowniku.';
      }
      case 'cite':
        return this.sources().find(({ code }) => code === target)?.text ?? 'Tego źródła nie ma na liście.';
      default:
        return target;
    }
  }

  protected followLink(): void {
    const link = this.clickedLink();
    const editor = this.editor();
    this.linkMenu().close();
    if (!link || !editor) return;
    // A link pasted from another page may carry anything; only an address of a page is opened.
    if (link.kind === 'url' && /^https?:\/\//i.test(link.target)) window.open(link.target, '_blank', 'noopener');
    if (link.kind === 'content') void this.router.navigate(['/materials', link.target]);
    const pos = link.kind === 'place' ? positionOf(editor.state.doc, link.target) : null;
    if (pos !== null) reveal(editor, pos, 'center');
  }

  protected editLink(): void {
    const link = this.clickedLink();
    const editor = this.editor();
    this.linkMenu().close();
    if (link && editor) void this.changeLink(editor, link.from, link.to);
  }

  protected unlink(): void {
    const link = this.clickedLink();
    this.linkMenu().close();
    if (!link) return;
    const chain = this.editor()?.chain().focus().setTextSelection({ from: link.from, to: link.to });
    // The number of a source says nothing without the source.
    if (link.kind === 'cite') chain?.deleteSelection().run();
    else chain?.unsetMark('link').setTextSelection(link.to).run();
  }

  private chooseMedia(kind: string, many = false): Promise<PickedMedia[]> {
    this.stopChoosing();
    return new Promise(resolve =>
      this.mediaChoice.set({
        kind,
        many,
        done: picked => {
          this.mediaChoice.set(null);
          resolve(picked);
        },
      }),
    );
  }

  private chooseMaterial(): Promise<Material | null> {
    this.stopChoosing();
    return new Promise(resolve =>
      this.materialChoice.set(() => {
        return (picked: Material | null) => {
          this.materialChoice.set(null);
          resolve(picked);
        };
      }),
    );
  }

  private stopChoosing(): void {
    this.mediaChoice()?.done([]);
    this.materialChoice()?.(null);
  }

  /** A file for the element whose settings are open. */
  protected async pickMedia(kind: string): Promise<void> {
    const editor = this.editor();
    const element = this.element();
    if (!editor || !element) return;
    const gallery = element.name === 'gallery';
    const picked = await this.chooseMedia(kind, gallery);
    // The text can be edited in the meantime.
    const node = editor.isDestroyed ? null : editor.state.doc.nodeAt(element.pos);
    if (!picked.length || node?.type.name !== element.name) return;
    const { tr } = editor.state;
    if (gallery) {
      tr.setNodeAttribute(element.pos, 'images', [...(node.attrs['images'] as GalleryImage[]), ...picked.map(imageOf)].slice(0, MAX_IMAGES));
    } else {
      tr.setNodeAttribute(element.pos, 'media', picked[0].code);
      if (kind === 'image') tr.setNodeAttribute(element.pos, 'alt', picked[0].alt || node.attrs['alt']);
    }
    editor.view.dispatch(tr);
  }

  protected async pickContent(): Promise<void> {
    const editor = this.editor();
    const element = this.element();
    const content = await this.chooseMaterial();
    if (!editor || !element || !content || editor.isDestroyed || editor.state.doc.nodeAt(element.pos)?.type.name !== element.name) return;
    editor.view.dispatch(editor.state.tr.setNodeAttribute(element.pos, 'code', content.id));
  }

  private async insertMedia(editor: Editor, kind: string): Promise<void> {
    const [picked] = await this.chooseMedia(kind);
    if (!picked || editor.isDestroyed) return;
    const texts =
      kind === 'image'
        ? { alt: picked.alt, caption: picked.caption }
        : kind === 'attachment'
          ? { label: picked.caption || picked.name }
          : { title: picked.caption };
    this.put(editor, { type: kind, attrs: { media: picked.code, ...texts } });
  }

  private async insertGallery(editor: Editor): Promise<void> {
    const picked = await this.chooseMedia('image', true);
    if (!picked.length || editor.isDestroyed) return;
    // A gallery has at least two images; one alone is an image.
    if (picked.length === 1) return void this.put(editor, { type: 'image', attrs: imageOf(picked[0]) });
    this.put(editor, { type: 'gallery', attrs: { images: picked.map(imageOf).slice(0, MAX_IMAGES) } });
  }

  private async insertContentCard(editor: Editor): Promise<void> {
    const content = await this.chooseMaterial();
    if (content && !editor.isDestroyed) this.put(editor, { type: 'content', attrs: { code: content.id } });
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
    select(editor, start);
    this.dismissed.set(false);
  }

  private wrap(editor: Editor, name: string, attrs: Record<string, string>): void {
    const wrapped = !editor.state.selection.empty && editor.chain().focus().wrapIn(name, attrs).run();
    if (!wrapped) this.put(editor, { type: name, attrs, content: [{ type: 'paragraph' }] });
  }

  private wrapList(editor: Editor, name: string, list: 'orderedList' | 'bulletList'): void {
    if (!editor.state.selection.empty) {
      if (!editor.isActive(list)) editor.chain().toggleList(list, 'listItem').run();
      const { $from } = editor.state.selection;
      if ($from.depth && $from.node(1).type.name === list) {
        const content = [$from.node(1).toJSON() as JSONContent];
        editor.chain().insertContentAt({ from: $from.before(1), to: $from.after(1) }, { type: name, content }).focus().run();
        return;
      }
    }
    this.put(editor, { type: name, content: [{ type: list, content: [{ type: 'listItem', content: [{ type: 'paragraph' }] }] }] });
  }

  private async titleOfContent(id: string): Promise<string> {
    return titleOf((await ok(contentsGet({ path: { id } }))).versions);
  }
}

const imageOf = ({ code, alt, caption }: PickedMedia): GalleryImage => ({ media: code, alt, caption });

const tableRow = (cell: 'tableHeader' | 'tableCell'): JSONContent => ({
  type: 'tableRow',
  content: [0, 1].map(() => ({ type: cell, content: [{ type: 'paragraph' }] })),
});

/** Pictures without a description for those who do not see them. */
function undescribedImages(doc: DocumentNode): number[] {
  const found: number[] = [];
  doc.descendants((node, pos) => {
    const images = node.type.name === 'image' ? [node.attrs as GalleryImage] : node.type.name === 'gallery' ? (node.attrs['images'] as GalleryImage[]) : [];
    if (images.some(({ alt }) => !alt.trim())) found.push(pos);
  });
  return found;
}
