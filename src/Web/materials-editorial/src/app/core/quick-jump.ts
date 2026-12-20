import { Component, computed, debounced, ElementRef, inject, resource, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ok } from './api';
import { Icon, type IconName } from './icon';
import { CONTENT_TYPES, MEDIA_KINDS, nameOf, newestOf, titleOf } from './labels';
import { contains } from './search';

interface Place {
  icon: IconName;
  name: string;
  about: string;
  link: unknown[];
  query?: Record<string, string>;
}

const SCREENS: Place[] = [
  { icon: 'attachment', name: 'Materiały', about: 'Lista', link: ['/materials'] },
  { icon: 'list', name: 'Kursy', about: 'Lista', link: ['/courses'] },
  { icon: 'image', name: 'Media', about: 'Biblioteka plików', link: ['/media'] },
  { icon: 'term', name: 'Słowniki', about: 'Kategorie, pojęcia, autorzy', link: ['/dictionaries'] },
];

const LIMIT = 6;

/** One field that looks in materials, courses and media at once and leads straight to what was found. */
@Component({
  selector: 'app-quick-jump',
  imports: [Icon],
  host: { '(document:keydown)': 'key($event)' },
  template: `
    <dialog #dialog class="jump" aria-label="Szukaj w panelu" (close)="query.set('')">
      <input #box type="search" aria-label="Szukaj w panelu" placeholder="Szukaj materiału, kursu albo pliku" autocomplete="off" [value]="query()" (input)="query.set(box.value); at.set(0)" (keydown.arrowdown)="move($event, 1)" (keydown.arrowup)="move($event, -1)" (keydown.enter)="go(places()[at()])" />
      <div class="places" role="listbox" aria-label="Wyniki">
        @for (place of places(); track $index) {
          <button type="button" role="option" [attr.aria-selected]="$index === at()" (mousemove)="at.set($index)" (click)="go(place)">
            <app-icon [name]="place.icon" />
            <span>{{ place.name }}<small>{{ place.about }}</small></span>
          </button>
        } @empty {
          <p class="soft" role="status">{{ searching() ? 'Szukam…' : 'Nic takiego nie ma.' }}</p>
        }
      </div>
    </dialog>
  `,
})
export class QuickJump {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly query = signal('');
  protected readonly at = signal(0);
  private readonly settled = debounced(() => this.query().trim(), 250);

  private readonly found = resource({
    params: () => this.settled.value() || undefined,
    loader: async ({ params: q, abortSignal: signal }): Promise<Place[]> => {
      const [contents, courses, media] = await Promise.all([
        ok(this.api.get('/v1/materials/editorial/contents', { params: { query: { q, limit: LIMIT } }, signal })),
        ok(this.api.get('/v1/materials/editorial/courses', { params: { query: { q, limit: LIMIT } }, signal })),
        ok(this.api.get('/v1/media', { params: { query: { q, limit: LIMIT } }, signal })),
      ]);
      return [
        ...contents.items.map(({ id, type, versions }): Place => ({ icon: 'attachment', name: titleOf(versions), about: nameOf(CONTENT_TYPES, type), link: ['/materials', id] })),
        ...courses.items.map(({ id, versions }): Place => ({ icon: 'list', name: titleOf(versions), about: 'Kurs', link: ['/courses', id, (newestOf(versions, 'pl') ?? versions[0])?.id ?? ''] })),
        ...media.items.map(({ code, kind, originalFileName, alt }): Place => ({ icon: 'image', name: originalFileName, about: [nameOf(MEDIA_KINDS, kind), alt].filter(Boolean).join(', '), link: ['/media'], query: { file: code } })),
      ];
    },
  });

  protected readonly searching = computed(() => !!this.query().trim() && (this.found.isLoading() || this.settled.value() !== this.query().trim()));
  protected readonly places = computed(() => {
    const query = this.query().trim();
    const screens = SCREENS.filter(({ name }) => !query || contains(name, query));
    return query && this.found.hasValue() && !this.searching() ? [...screens, ...this.found.value()] : screens;
  });

  open(): void {
    const dialog = this.dialog().nativeElement;
    if (!dialog.open) dialog.showModal();
  }

  /** A slash opens the search from anywhere outside a field. */
  protected key(event: KeyboardEvent): void {
    const target = event.target as HTMLElement | null;
    if (event.key !== '/' || event.ctrlKey || event.metaKey || event.altKey || target?.closest('input, textarea, select, [contenteditable]')) return;
    event.preventDefault();
    this.open();
  }

  protected move(event: Event, by: number): void {
    event.preventDefault();
    const count = this.places().length;
    if (count) this.at.update(at => (at + by + count) % count);
  }

  protected go(place: Place | undefined): void {
    if (!place) return;
    this.dialog().nativeElement.close();
    void this.router.navigate(place.link, { queryParams: place.query });
  }
}
