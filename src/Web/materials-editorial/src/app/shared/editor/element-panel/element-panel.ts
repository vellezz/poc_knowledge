import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Editor } from '@tiptap/core';
import { Icon } from '../../icon/icon';
import { EMBED_KINDS } from '../../labels';
import { currentBlock, duplicateBlock, moveBlock, paragraphUnder } from '../blocks';
import { ELEMENT_NAMES, type ElementAt, type GalleryImage } from '../nodes';
import { fieldValue } from '../write-markdown';

interface Field {
  name: string;
  label: string;
  hint?: string;
}

const DESCRIPTION = { label: 'Co widać na obrazie', hint: 'Dla osób, które go nie zobaczą.' };

const FIELDS: Record<string, Field[]> = {
  image: [
    { name: 'alt', ...DESCRIPTION },
    { name: 'caption', label: 'Podpis pod obrazem' },
  ],
  video: [{ name: 'title', label: 'Podpis' }],
  audio: [{ name: 'title', label: 'Podpis' }],
  attachment: [{ name: 'label', label: 'Nazwa, którą zobaczy czytelnik' }],
  stat: [
    { name: 'value', label: 'Liczba' },
    { name: 'label', label: 'Co oznacza' },
  ],
  callout: [{ name: 'title', label: 'Tytuł' }],
  quote: [
    { name: 'author', label: 'Autor' },
    { name: 'source', label: 'Skąd pochodzi' },
  ],
  steps: [{ name: 'title', label: 'Tytuł' }],
  takeaways: [{ name: 'title', label: 'Tytuł' }],
  checklist: [{ name: 'title', label: 'Tytuł' }],
  expandable: [{ name: 'title', label: 'Tytuł, który czytelnik dotyka' }],
  linkCard: [
    { name: 'url', label: 'Adres strony', hint: 'Zaczyna się od https://.' },
    { name: 'title', label: 'Tytuł' },
    { name: 'source', label: 'Skąd pochodzi' },
  ],
  embed: [{ name: 'code', label: 'Kod', hint: '22 znaki. Skopiuj go z miejsca, w którym powstał ten quiz, ćwiczenie albo test.' }],
};

const VARIANTS = [
  { code: 'tip', label: 'Wskazówka' },
  { code: 'info', label: 'Informacja' },
  { code: 'warning', label: 'Ostrzeżenie' },
  { code: 'doctor', label: 'Do lekarza' },
];

/** Settings of the element that holds the cursor. */
@Component({
  selector: 'app-element-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, Icon],
  templateUrl: './element-panel.html',
  styleUrl: './element-panel.scss',
})
export class ElementPanel {
  readonly editor = input.required<Editor>();
  readonly element = input.required<ElementAt>();
  readonly editable = input(true);
  /** Where the button over the settings leads. */
  readonly back = input.required<string>();
  readonly closed = output<void>();
  readonly pickMedia = output<string>();
  readonly pickContent = output<void>();

  protected readonly variants = VARIANTS;
  protected readonly embedKinds = Object.entries(EMBED_KINDS);
  protected readonly name = computed(() => ELEMENT_NAMES[this.element().name]);
  protected readonly fields = computed(() => FIELDS[this.element().name] ?? []);
  protected readonly images = computed(() => (this.element().node.attrs['images'] ?? []) as GalleryImage[]);
  protected readonly columns = computed(() => this.element().node.firstChild?.childCount ?? 0);
  protected readonly mediaKind = computed(() => {
    const { name } = this.element();
    return ['image', 'video', 'audio', 'attachment'].includes(name) ? name : null;
  });
  protected readonly place = computed(() => {
    this.element();
    const block = currentBlock(this.editor());
    return { first: !block?.index, last: block?.index === this.editor().state.doc.childCount - 1 };
  });

  protected attr = (name: string) => String(this.element().node.attrs[name] ?? '');
  protected tidy = fieldValue;

  protected set(name: string, value: unknown): void {
    const { node, pos } = this.element();
    if (node.attrs[name] === value) return;
    const { view } = this.editor();
    view.dispatch(view.state.tr.setNodeAttribute(pos, name, value));
  }

  protected setImage(index: number, change: Partial<GalleryImage>): void {
    this.set('images', this.images().map((image, at) => (at === index ? { ...image, ...change } : image)));
  }

  protected moveUp(index: number): void {
    const images = [...this.images()];
    images.splice(index - 1, 0, ...images.splice(index, 1));
    this.set('images', images);
  }

  protected dropImage(index: number): void {
    this.set('images', this.images().filter((_, at) => at !== index));
  }

  protected append(type: 'checkItem' | 'faqItem'): void {
    const { node, pos } = this.element();
    const end = pos + node.nodeSize - 1;
    const question = type === 'faqItem';
    const content = question ? [{ type: 'faqQuestion' }, { type: 'paragraph' }] : undefined;
    this.editor().chain().insertContentAt(end, { type, content }).focus(end + (question ? 2 : 1)).run();
  }

  protected table(command: 'addRowAfter' | 'deleteRow' | 'addColumnAfter' | 'deleteColumn'): void {
    this.editor().chain().focus()[command]().run();
  }

  protected move(step: -1 | 1): void {
    const block = currentBlock(this.editor());
    if (block) moveBlock(this.editor(), block, step);
  }

  protected duplicate(): void {
    const block = currentBlock(this.editor());
    if (block) duplicateBlock(this.editor(), block);
  }

  protected writeUnder(): void {
    const block = currentBlock(this.editor());
    if (block) paragraphUnder(this.editor(), block);
  }

  protected remove(): void {
    const { node, pos } = this.element();
    this.editor().chain().deleteRange({ from: pos, to: pos + node.nodeSize }).focus().run();
  }
}
