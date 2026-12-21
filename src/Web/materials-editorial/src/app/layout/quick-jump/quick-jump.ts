import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, linkedSignal, resource, signal, viewChild } from '@angular/core';
import { debounced } from '../../shared/debounced';
import { form, FormField } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { ok } from '../../core/api';
import { Icon, type IconName } from '../../shared/icon/icon';
import { CONTENT_TYPES, MEDIA_KINDS, nameOf, newestOf, titleOf } from '../../shared/labels';
import { contains } from '../../shared/search';
import { contentsList, coursesList, mediaList } from '../../api/generated';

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
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, Icon, FormField],
  host: { '(document:keydown)': 'key($event)' },
  templateUrl: './quick-jump.html',
  styleUrl: './quick-jump.scss',
})
export class QuickJump {
  private readonly router = inject(Router);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly query = signal('');
  protected readonly fields = { query: form(this.query) };
  /** The first place again after every letter. */
  protected readonly at = linkedSignal({ source: this.query, computation: () => 0 });
  private readonly settled = debounced(() => this.query().trim(), 250);

  private readonly found = resource({
    params: () => this.settled.value() || undefined,
    loader: async ({ params: q, abortSignal: signal }): Promise<Place[]> => {
      const [contents, courses, media] = await Promise.all([
        ok(contentsList({ query: { q, limit: LIMIT }, signal })),
        ok(coursesList({ query: { q, limit: LIMIT }, signal })),
        ok(mediaList({ query: { q, limit: LIMIT }, signal })),
      ]);
      return [
        ...contents.items.map(({ id, type, versions }): Place => ({ icon: 'attachment', name: titleOf(versions), about: nameOf(CONTENT_TYPES, type), link: ['/materials', id] })),
        ...courses.items.map(({ id, versions }): Place => ({ icon: 'list', name: titleOf(versions), about: 'Kurs', link: ['/courses', id, (newestOf(versions, 'pl') ?? versions[0])?.id ?? ''] })),
        ...media.items.map(({ code, kind, originalFileName, alt }): Place => ({ icon: 'image', name: originalFileName, about: [nameOf(MEDIA_KINDS, kind), alt].filter(Boolean).join(', '), link: ['/media'], query: { file: code } })),
      ];
    },
  });

  protected readonly searching = computed(() => !!this.query().trim() && (this.found.isLoading() || this.settled.value() !== this.query().trim()));
  protected readonly failed = computed(() => !!this.query().trim() && !this.searching() && !!this.found.error());
  protected readonly places = computed(() => {
    const query = this.query().trim();
    const screens = SCREENS.filter(({ name }) => !query || contains(name, query));
    return query && this.found.hasValue() && !this.searching() ? [...screens, ...this.found.value()] : screens;
  });

  protected again(): void {
    this.found.reload();
  }

  open(): void {
    const dialog = this.dialog().nativeElement;
    if (!dialog.open) dialog.showModal();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  /** A click beside the window lands on the dialog itself, which is the darkened rest of the screen. */
  protected outside(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.close();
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
