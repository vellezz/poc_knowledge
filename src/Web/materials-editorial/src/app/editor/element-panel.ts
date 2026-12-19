import { Component, computed, input, output } from '@angular/core';
import type { Editor } from '@tiptap/core';
import { EMBED_KINDS } from '../core/labels';
import { ELEMENT_NAMES, type ElementAt, type GalleryImage } from './nodes';
import { fieldValue } from './write-markdown';

interface Field {
  name: string;
  label: string;
  hint?: string;
}

const FIELDS: Record<string, Field[]> = {
  image: [
    { name: 'alt', label: 'Tekst alternatywny (wymagany)', hint: 'Co widać na obrazie, dla osób, które go nie zobaczą.' },
    { name: 'caption', label: 'Podpis' },
  ],
  video: [{ name: 'title', label: 'Tytuł' }],
  audio: [{ name: 'title', label: 'Tytuł' }],
  attachment: [{ name: 'label', label: 'Etykieta (wymagana)' }],
  stat: [
    { name: 'value', label: 'Liczba (wymagana)' },
    { name: 'label', label: 'Opis (wymagany)' },
  ],
  callout: [{ name: 'title', label: 'Tytuł' }],
  quote: [
    { name: 'author', label: 'Autor' },
    { name: 'source', label: 'Źródło' },
  ],
  steps: [{ name: 'title', label: 'Tytuł' }],
  takeaways: [{ name: 'title', label: 'Tytuł' }],
  checklist: [{ name: 'title', label: 'Tytuł' }],
  expandable: [{ name: 'title', label: 'Tytuł (wymagany)' }],
  linkCard: [
    { name: 'url', label: 'Adres https (wymagany)' },
    { name: 'title', label: 'Tytuł (wymagany)' },
    { name: 'source', label: 'Źródło' },
  ],
  embed: [{ name: 'code', label: 'Kod (wymagany)', hint: '22 znaki; kod nadaje serwis, z którego element pochodzi.' }],
};

const VARIANTS = [
  { code: 'info', label: 'Informacja' },
  { code: 'tip', label: 'Wskazówka' },
  { code: 'warning', label: 'Ostrzeżenie' },
  { code: 'doctor', label: 'Do lekarza' },
];

/** Settings of the element that holds the cursor. */
@Component({
  selector: 'app-element-panel',
  template: `
    @if (element(); as current) {
      <h3>{{ name() }}</h3>
      @if (!editable()) {
        <p class="muted">Tę wersję można tylko oglądać.</p>
      }
      <fieldset class="plain" [disabled]="!editable()">
        @if (current.name === 'callout') {
          <div class="variants" role="group" aria-label="Wariant">
            @for (variant of variants; track variant.code) {
              <button type="button" [class]="'variant ' + variant.code" [attr.aria-pressed]="attr('variant') === variant.code" (click)="set('variant', variant.code)">{{ variant.label }}</button>
            }
          </div>
        }
        @if (current.name === 'embed') {
          <label>Rodzaj
            <select #kind (change)="set('kind', kind.value)">
              @for (option of embedKinds; track option[0]) {
                <option [value]="option[0]" [selected]="option[0] === attr('kind')">{{ option[1] }}</option>
              }
            </select>
          </label>
        }
        @for (field of fields(); track field.name) {
          <label>{{ field.label }}
            <input #box maxlength="500" [value]="attr(field.name)" (input)="set(field.name, box.value)" (blur)="set(field.name, tidy(box.value))" />
            @if (field.hint) {
              <small>{{ field.hint }}</small>
            }
          </label>
        }
        @switch (current.name) {
          @case ('quote') {
            <label class="check"><input #pull type="checkbox" [checked]="attr('variant') === 'pull'" (change)="set('variant', pull.checked ? 'pull' : '')" /> Wyróżniony w tekście</label>
          }
          @case ('gallery') {
            @for (image of images(); track $index; let index = $index, first = $first) {
              <div class="box">
                <label>Tekst alternatywny (wymagany)<input #alt [value]="image.alt" (input)="setImage(index, { alt: alt.value })" /></label>
                <label>Podpis<input #caption [value]="image.caption" (input)="setImage(index, { caption: caption.value })" /></label>
                <div class="row">
                  <button type="button" [disabled]="first" (click)="moveUp(index)">W górę</button>
                  <button type="button" class="danger" (click)="dropImage(index)">Usuń obraz</button>
                </div>
              </div>
            }
            <button type="button" [disabled]="images().length >= 10" (click)="pickMedia.emit('image')">Dodaj obraz</button>
          }
          @case ('content') {
            <button type="button" (click)="pickContent.emit()">Wybierz materiał</button>
          }
          @case ('checklist') {
            <button type="button" (click)="append('checkItem')">Dodaj pozycję</button>
          }
          @case ('faq') {
            <button type="button" (click)="append('faqItem')">Dodaj pytanie</button>
          }
          @case ('table') {
            <div class="row wrap">
              <button type="button" (click)="table('addRowAfter')">Dodaj wiersz</button>
              <button type="button" [disabled]="current.node.childCount <= 2" (click)="table('deleteRow')">Usuń wiersz</button>
              <button type="button" [disabled]="columns() >= 3" (click)="table('addColumnAfter')">Dodaj kolumnę</button>
              <button type="button" [disabled]="columns() <= 1" (click)="table('deleteColumn')">Usuń kolumnę</button>
            </div>
            <p class="muted">Tabela ma najwyżej 3 kolumny.</p>
          }
        }
        @if (mediaKind(); as kind) {
          <button type="button" (click)="pickMedia.emit(kind)">{{ attr('media') ? 'Zmień plik' : 'Wybierz plik' }}</button>
        }
        <button type="button" (click)="paragraphBelow()">Akapit pod spodem</button>
        <button type="button" class="danger" (click)="remove()">Usuń element</button>
      </fieldset>
    } @else {
      <p class="muted">Kliknij obraz, wideo, ramkę albo inny wstawiony element, żeby zobaczyć jego ustawienia. Zwykły tekst formatujesz na pasku narzędzi.</p>
    }
  `,
})
export class ElementPanel {
  readonly editor = input.required<Editor>();
  readonly element = input.required<ElementAt | null>();
  readonly editable = input(true);
  readonly pickMedia = output<string>();
  readonly pickContent = output<void>();

  protected readonly variants = VARIANTS;
  protected readonly embedKinds = Object.entries(EMBED_KINDS);
  protected readonly name = computed(() => ELEMENT_NAMES[this.element()?.name ?? ''] ?? '');
  protected readonly fields = computed(() => FIELDS[this.element()?.name ?? ''] ?? []);
  protected readonly images = computed(() => (this.element()?.node.attrs['images'] ?? []) as GalleryImage[]);
  protected readonly columns = computed(() => this.element()?.node.firstChild?.childCount ?? 0);
  protected readonly mediaKind = computed(() => {
    const name = this.element()?.name ?? '';
    return ['image', 'video', 'audio', 'attachment'].includes(name) ? name : null;
  });

  protected attr = (name: string) => String(this.element()?.node.attrs[name] ?? '');
  protected tidy = fieldValue;

  protected set(name: string, value: unknown): void {
    const element = this.element();
    if (!element || element.node.attrs[name] === value) return;
    const { view } = this.editor();
    view.dispatch(view.state.tr.setNodeAttribute(element.pos, name, value));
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
    const element = this.element();
    if (!element) return;
    const end = element.pos + element.node.nodeSize - 1;
    const question = type === 'faqItem';
    const content = question ? [{ type: 'faqQuestion' }, { type: 'paragraph' }] : undefined;
    this.editor().chain().insertContentAt(end, { type, content }).focus(end + (question ? 2 : 1)).run();
  }

  protected table(command: 'addRowAfter' | 'deleteRow' | 'addColumnAfter' | 'deleteColumn'): void {
    this.editor().chain().focus()[command]().run();
  }

  protected paragraphBelow(): void {
    const element = this.element();
    if (!element) return;
    // Only the document itself takes a paragraph after every element.
    const { $from } = this.editor().state.selection;
    const after = $from.depth ? $from.after(1) : element.pos + element.node.nodeSize;
    this.editor().chain().insertContentAt(after, { type: 'paragraph' }).focus(after + 1).run();
  }

  protected remove(): void {
    const element = this.element();
    if (element) this.editor().chain().deleteRange({ from: element.pos, to: element.pos + element.node.nodeSize }).focus().run();
  }
}
