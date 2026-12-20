import { Component, computed, input, output } from '@angular/core';
import type { Editor } from '@tiptap/core';
import { Icon } from '../core/icon';
import { EMBED_KINDS } from '../core/labels';
import { currentBlock, duplicateBlock, moveBlock, paragraphUnder } from './blocks';
import { ELEMENT_NAMES, type ElementAt, type GalleryImage } from './nodes';
import { fieldValue } from './write-markdown';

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
  imports: [Icon],
  template: `
    <button type="button" class="quiet" (click)="closed.emit()"><app-icon name="back" />{{ back() }}</button>
    <h2>{{ name() }}</h2>
    <fieldset [disabled]="!editable()">
      @if (element().name === 'callout') {
        <div class="variants" role="group" aria-label="Rodzaj ramki">
          @for (variant of variants; track variant.code) {
            <button type="button" [class]="'variant ' + variant.code" [attr.aria-pressed]="attr('variant') === variant.code" (click)="set('variant', variant.code)">{{ variant.label }}</button>
          }
        </div>
      }
      @if (element().name === 'embed') {
        <label>Rodzaj
          <select #kind (change)="set('kind', kind.value)">
            @for (option of embedKinds; track option[0]) {
              <option [value]="option[0]" [selected]="option[0] === attr('kind')">{{ option[1] }}</option>
            }
          </select>
        </label>
      }
      @if (mediaKind(); as kind) {
        <button type="button" (click)="pickMedia.emit(kind)">{{ attr('media') ? 'Zmień plik' : 'Wybierz plik' }}</button>
      }
      @for (field of fields(); track field.name) {
        <label>{{ field.label }}
          <input #box maxlength="500" [value]="attr(field.name)" (input)="set(field.name, box.value)" (blur)="set(field.name, tidy(box.value))" />
          @if (field.hint) {
            <small>{{ field.hint }}</small>
          }
        </label>
      }
      @switch (element().name) {
        @case ('quote') {
          <label class="check"><input #pull type="checkbox" [checked]="attr('variant') === 'pull'" (change)="set('variant', pull.checked ? 'pull' : '')" /> Duży, wyróżniony w tekście</label>
        }
        @case ('gallery') {
          @for (image of images(); track $index; let index = $index, first = $first) {
            <div class="box">
              <label>{{ index + 1 }}. Co widać na obrazie<input #alt [value]="image.alt" (input)="setImage(index, { alt: alt.value })" /></label>
              <label>Podpis<input #caption [value]="image.caption" (input)="setImage(index, { caption: caption.value })" /></label>
              <div class="row">
                <button type="button" [disabled]="first" (click)="moveUp(index)">Wcześniej</button>
                <button type="button" class="danger" (click)="dropImage(index)">Usuń obraz</button>
              </div>
            </div>
          }
          <button type="button" [disabled]="images().length >= 10" (click)="pickMedia.emit('image')">Dodaj obrazy</button>
        }
        @case ('content') {
          <button type="button" (click)="pickContent.emit()">{{ attr('code') ? 'Zmień materiał' : 'Wybierz materiał' }}</button>
        }
        @case ('checklist') {
          <button type="button" (click)="append('checkItem')">Dodaj punkt</button>
        }
        @case ('faq') {
          <button type="button" (click)="append('faqItem')">Dodaj pytanie</button>
        }
        @case ('table') {
          <div class="pair">
            <button type="button" (click)="table('addRowAfter')">Dodaj wiersz</button>
            <button type="button" [disabled]="element().node.childCount <= 2" (click)="table('deleteRow')">Usuń wiersz</button>
            <button type="button" [disabled]="columns() >= 3" (click)="table('addColumnAfter')">Dodaj kolumnę</button>
            <button type="button" [disabled]="columns() <= 1" (click)="table('deleteColumn')">Usuń kolumnę</button>
          </div>
          <p class="soft small">Tabela ma najwyżej 3 kolumny, żeby zmieściła się na telefonie.</p>
        }
      }
      <div class="pair">
        <button type="button" [disabled]="place().first" (click)="move(-1)">Wyżej</button>
        <button type="button" [disabled]="place().last" (click)="move(1)">Niżej</button>
        <button type="button" (click)="duplicate()">Powiel</button>
        <button type="button" class="danger" (click)="remove()">Usuń</button>
      </div>
      <button type="button" (click)="writeUnder()">Pisz pod spodem</button>
    </fieldset>
  `,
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
