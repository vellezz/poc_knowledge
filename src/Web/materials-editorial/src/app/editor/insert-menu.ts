import { Component, computed, input, linkedSignal, output, signal, viewChild } from '@angular/core';
import { Icon, type IconName } from '../core/icon';
import { Popup } from '../core/popup';

export interface Insertion {
  name: string;
  /** How many letters, "/" included, were typed to find it. */
  typed: number;
}

interface Item {
  name: string;
  label: string;
  text: string;
  icon: IconName;
}

const GROUPS: { group: string; items: Item[] }[] = [
  {
    group: 'Tekst',
    items: [
      { name: 'heading2', label: 'Nagłówek 1', text: 'Duża część tekstu', icon: 'heading1' },
      { name: 'heading3', label: 'Nagłówek 2', text: 'Mniejsza część', icon: 'heading2' },
      { name: 'bulletList', label: 'Lista', text: 'Punkty jeden pod drugim', icon: 'list' },
      { name: 'orderedList', label: 'Lista numerowana', text: 'Punkty z numerami', icon: 'numbers' },
    ],
  },
  {
    group: 'Media',
    items: [
      { name: 'image', label: 'Obraz', text: 'Z mediów albo z dysku', icon: 'image' },
      { name: 'gallery', label: 'Galeria', text: 'Kilka obrazów obok siebie', icon: 'gallery' },
      { name: 'video', label: 'Wideo', text: 'Film z mediów', icon: 'video' },
      { name: 'audio', label: 'Audio', text: 'Nagranie z mediów', icon: 'audio' },
      { name: 'attachment', label: 'Załącznik', text: 'Plik do pobrania', icon: 'attachment' },
    ],
  },
  {
    group: 'Wyróżnienia',
    items: [
      { name: 'callout', label: 'Ramka', text: 'Wskazówka, ostrzeżenie, do lekarza', icon: 'callout' },
      { name: 'quote', label: 'Cytat', text: 'Z autorem albo bez', icon: 'quote' },
      { name: 'stat', label: 'Liczba', text: 'Duża liczba z opisem', icon: 'stat' },
      { name: 'takeaways', label: 'Wnioski', text: 'Co warto zapamiętać', icon: 'takeaways' },
    ],
  },
  {
    group: 'Układ',
    items: [
      { name: 'steps', label: 'Kroki', text: 'Instrukcja krok po kroku', icon: 'numbers' },
      { name: 'checklist', label: 'Lista do odhaczania', text: 'Czytelnik zaznacza punkty', icon: 'checklist' },
      { name: 'expandable', label: 'Rozwijany fragment', text: 'Ukryty, aż czytelnik dotknie', icon: 'expandable' },
      { name: 'faq', label: 'Pytania i odpowiedzi', text: 'Lista pytań', icon: 'faq' },
      { name: 'table', label: 'Tabela', text: 'Do trzech kolumn', icon: 'table' },
      { name: 'horizontalRule', label: 'Linia', text: 'Oddziela części tekstu', icon: 'line' },
    ],
  },
  {
    group: 'Powiązania',
    items: [
      { name: 'content', label: 'Inny materiał', text: 'Karta z przejściem', icon: 'card' },
      { name: 'linkCard', label: 'Karta linku', text: 'Strona w internecie', icon: 'link' },
      { name: 'embed', label: 'Quiz, ćwiczenie, test', text: 'Z innej części aplikacji', icon: 'quiz' },
    ],
  },
];

/** Everything that can be put into the text. After "/" the typing goes on in the text and narrows the menu. */
@Component({
  selector: 'app-insert-menu',
  imports: [Popup, Icon],
  template: `
    <app-popup label="Wstaw" [look]="query() === null ? 'insert wide' : 'insert'" (closed)="closed.emit()">
      @for (group of found(); track group.group) {
        @if (query() === null) {
          <h3>{{ group.group }}</h3>
        }
        <div class="grid">
          @for (item of group.items; track item.name) {
            <button type="button" [class.at]="item.name === current()?.name" [attr.aria-label]="item.label" (mousedown)="$event.preventDefault()" (click)="choose(item.name)">
              <app-icon [name]="item.icon" /><span>{{ item.label }}<small>{{ item.text }}</small></span>
            </button>
          }
        </div>
      }
    </app-popup>
  `,
})
export class InsertMenu {
  /** The description of a course has no checklist. */
  readonly course = input(false);
  readonly pick = output<Insertion>();
  readonly closed = output<void>();

  private readonly popup = viewChild.required(Popup);
  /** The text after "/", or null when the menu was opened with a button. */
  readonly query = signal<string | null>(null);
  readonly shown = computed(() => this.popup().shown());

  protected readonly found = computed(() => {
    const query = (this.query() ?? '').toLowerCase();
    return GROUPS.map(({ group, items }) => ({
      group,
      items: items.filter(item => item.label.toLowerCase().includes(query) && !(this.course() && item.name === 'checklist')),
    })).filter(({ items }) => items.length);
  });
  private readonly items = computed(() => this.found().flatMap(({ items }) => items));
  private readonly at = linkedSignal({ source: this.items, computation: () => 0 });
  protected readonly current = computed(() => (this.query() === null ? undefined : this.items()[this.at()]));

  open(place: DOMRect, query: string | null = null): void {
    this.query.set(query);
    if (query !== null && !this.items().length) return this.close();
    this.popup().open(place);
  }

  close(): void {
    this.popup().close();
  }

  /** A key pressed in the text while the menu is open; true when it was meant for the menu. */
  key(name: string): boolean {
    if (!this.shown() || this.query() === null) return false;
    if (name === 'Enter') this.choose(this.current()!.name);
    else if (name === 'Escape') this.close();
    else if (name === 'ArrowDown') this.at.update(at => (at + 1) % this.items().length);
    else if (name === 'ArrowUp') this.at.update(at => (at - 1 + this.items().length) % this.items().length);
    else return false;
    return true;
  }

  protected choose(name: string): void {
    const query = this.query();
    this.close();
    this.pick.emit({ name, typed: query === null ? 0 : query.length + 1 });
  }
}
