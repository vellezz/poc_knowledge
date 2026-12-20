import { Component, computed, debounced, type ElementRef, inject, input, linkedSignal, resource, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { Icon } from '../core/icon';
import { dayOf, fileSize, MEDIA_STATES, nameOf, titleOf } from '../core/labels';
import { ListFilters, type MediaView } from '../core/list-filters';
import { paged } from '../core/paged';
import { Permissions } from '../core/permissions';
import { Problem } from '../core/ui';
import { extensionsOf } from './file-types';
import { MediaDetails } from './media-details';
import { MediaPreviews } from './media-previews';
import { MediaRemoval } from './media-removal';
import { MediaThumb } from './media-thumb';
import { UploadQueue } from './upload-queue';

type Item = Schemas['MediaListItem'];

const PAGE = 40;
/** The most files one answer of the service has. */
const MOST = 100;

const VIEWS: [MediaView, string][] = [
  ['all', 'Wszystkie'],
  ['undescribed', 'Bez opisu'],
  ['unused', 'Nieużywane'],
  ['preparing', 'W przygotowaniu'],
];

const KINDS = [
  ['image', 'Obrazy'],
  ['video', 'Wideo'],
  ['audio', 'Nagrania'],
  ['attachment', 'Pliki do pobrania'],
];

const ORDERS = [
  ['newest', 'Najnowsze'],
  ['oldest', 'Najstarsze'],
  ['name', 'Nazwa od A do Z'],
  ['largest', 'Największe'],
];

@Component({
  selector: 'app-media-screen',
  imports: [Problem, MediaThumb, MediaDetails, Icon],
  host: {
    '(window:beforeunload)': 'warn($event)',
    '(dragover)': 'over($event)',
    '(dragleave)': 'dropping.set(false)',
    '(drop)': 'dropped($event)',
  },
  template: `
    <main class="screen wide" [class.dropping]="dropping()">
      <div class="head">
        <h1>Media</h1>
        @if (writable()) {
          <span class="soft hint">Przeciągnij pliki w dowolne miejsce tej strony.</span>
          <button type="button" class="primary" (click)="file.click()"><app-icon name="upload" />Dodaj pliki</button>
          <input #file type="file" multiple hidden aria-label="Nowe pliki" [accept]="accepted" (change)="upload(file)" />
        }
      </div>
      <div class="filters">
        <input #search type="search" aria-label="Szukaj pliku" placeholder="Szukaj po nazwie lub opisie" [value]="filters.query()" (input)="filters.query.set(search.value)" />
        <select #kindBox aria-label="Rodzaj" (change)="filters.kind.set(kindBox.value)">
          <option value="">Wszystkie rodzaje</option>
          @for (option of kinds; track option[0]) {
            <option [value]="option[0]" [selected]="filters.kind() === option[0]">{{ option[1] }}</option>
          }
        </select>
        <input #place type="search" list="materials" aria-label="Materiał" placeholder="Ze wszystkich materiałów" [value]="materialText()" (input)="lookFor(place.value)" />
        <datalist id="materials">
          @for (option of materials(); track option.id) {
            <option [value]="option.title"></option>
          }
        </datalist>
        <select #orderBox aria-label="Kolejność" (change)="filters.sort.set(orderBox.value)">
          @for (option of orders; track option[0]) {
            <option [value]="option[0]" [selected]="filters.sort() === option[0]">{{ option[1] }}</option>
          }
        </select>
        <div class="segments" role="group" aria-label="Wygląd">
          <button type="button" [attr.aria-pressed]="filters.tiles()" (click)="filters.tiles.set(true)">Kafelki</button>
          <button type="button" [attr.aria-pressed]="!filters.tiles()" (click)="filters.tiles.set(false)">Lista</button>
        </div>
      </div>
      <app-problem [error]="error() ?? list.error()" />
      <div class="files" [class.open]="selected()">
        <div class="found">
          @if (marked().size) {
            <div class="marked" role="group" aria-label="Zaznaczone pliki">
              <b role="status">Zaznaczono: {{ marked().size }}</b>
              <button type="button" (click)="markAll()">Zaznacz wszystkie na liście ({{ list.items().length }})</button>
              <button type="button" (click)="downloadMarked()">Pobierz</button>
              @if (removable()) {
                <button type="button" class="danger" [disabled]="removing()" (click)="removeMarked()">Usuń</button>
              }
              <button type="button" class="quiet" (click)="marked.set(none)">Odznacz</button>
            </div>
          } @else {
            <div class="views">
              <div class="segments" role="group" aria-label="Pokaż">
                @for (view of views; track view[0]) {
                  <button type="button" [attr.aria-pressed]="filters.view() === view[0]" (click)="filters.view.set(view[0])">{{ view[1] }} {{ countOf(view[0]) }}</button>
                }
              </div>
              @if (filtered()) {
                <button type="button" class="quiet" (click)="clear()">Wyczyść filtry</button>
              }
              @if (filters.view() === 'undescribed' && list.items().length && writable()) {
                <button type="button" (click)="fill()">Uzupełnij po kolei</button>
              }
            </div>
          }
          @if (!list.items().length) {
            <p class="none">{{ list.loading() ? 'Wczytywanie…' : filtered() || filters.view() !== 'all' ? 'Nic nie pasuje do wybranych filtrów.' : 'Nie ma jeszcze plików. Przeciągnij je tutaj z dysku.' }}</p>
          } @else if (filters.tiles()) {
            <div class="tiles" [class.marking]="marked().size">
              @for (item of list.items(); track item.code; let at = $index) {
                <div class="slot">
                  <input #box type="checkbox" [attr.aria-label]="'Zaznacz: ' + item.originalFileName" [checked]="marked().has(item.code)" (click)="mark(at, box.checked, $event.shiftKey)" />
                  <button type="button" class="tile" [attr.aria-pressed]="selected() === item.code" (click)="select(item.code)">
                    <app-media-thumb [code]="item.code" [kind]="item.kind" [status]="item.status" />
                    <b>{{ item.originalFileName }}</b>
                    <small [class.warn]="bare(item)">{{ stateOf(item) }}</small>
                  </button>
                </div>
              }
            </div>
          } @else {
            <table>
              <thead>
                <tr><th></th><th>Plik</th><th>Użycie</th><th>Rozmiar</th><th>Dodano</th></tr>
              </thead>
              <tbody>
                @for (item of list.items(); track item.code; let at = $index) {
                  <tr [class.on]="selected() === item.code">
                    <td><input #box type="checkbox" [attr.aria-label]="'Zaznacz: ' + item.originalFileName" [checked]="marked().has(item.code)" (click)="mark(at, box.checked, $event.shiftKey)" /></td>
                    <td>
                      <button type="button" class="line" [attr.aria-pressed]="selected() === item.code" (click)="select(item.code)">
                        <app-media-thumb [code]="item.code" [kind]="item.kind" [status]="item.status" />
                        <span><b>{{ item.originalFileName }}</b><small [class.warn]="bare(item)">{{ item.alt || (bare(item) ? 'Bez opisu' : '') }}</small></span>
                      </button>
                    </td>
                    <td>{{ useOf(item.code) }}</td>
                    <td>{{ sizeOf(item.sizeBytes) }}</td>
                    <td>{{ dayOf(item.createdAt) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
          @if (list.hasMore()) {
            <button type="button" class="more" [disabled]="list.loadingMore()" (click)="list.more()">Pokaż więcej</button>
          }
        </div>
        @if (selected(); as code) {
          <aside aria-label="Plik">
            <app-media-details
              [code]="code"
              [first]="index() <= 0"
              [last]="index() < 0 || index() === list.items().length - 1"
              [filling]="toFill()"
              (step)="step($event)"
              (fillNext)="fillNext()"
              (zoom)="zoomBox().nativeElement.showModal()"
              (download)="download([code])"
              (closed)="close()"
              (changedFile)="refresh()"
              (deleted)="forget([$event])"
            />
          </aside>
        }
      </div>
    </main>
    <dialog #zoomed class="zoom" aria-label="Duży podgląd" (keydown.arrowleft)="step(-1)" (keydown.arrowright)="step(1)">
      <div class="row">
        <b class="grow">{{ current()?.originalFileName }}</b>
        <button type="button" [disabled]="index() <= 0" (click)="step(-1)">Poprzedni</button>
        <button type="button" [disabled]="index() < 0 || index() === list.items().length - 1" (click)="step(1)">Następny</button>
        <button type="button" (click)="zoomed.close()">Zamknij</button>
      </div>
      <div class="picture">
        @if (selected(); as code) {
          @if (current()?.kind ?? 'image'; as kind) {
            <app-media-thumb [code]="code" [kind]="kind" [status]="current()?.status ?? 'ready'" />
          }
        }
      </div>
      <p>{{ current()?.alt || 'Bez opisu' }}</p>
    </dialog>
  `,
})
export class MediaScreen {
  /** A file to show at once. */
  readonly file = input<string>();
  /** Images to describe one after another. */
  readonly describe = input<string>();

  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly permissions = inject(Permissions);
  private readonly queue = inject(UploadQueue);
  private readonly removal = inject(MediaRemoval);
  private readonly previews = inject(MediaPreviews);

  protected readonly views = VIEWS;
  protected readonly kinds = KINDS;
  protected readonly orders = ORDERS;
  protected readonly accepted = extensionsOf();
  protected readonly none: ReadonlySet<string> = new Set();
  protected sizeOf = fileSize;
  protected dayOf = dayOf;

  protected readonly filters = inject(ListFilters).media;
  private readonly settled = debounced(() => this.filters.query().trim(), 300);
  protected readonly filtered = computed(() => !!(this.filters.query() || this.filters.kind() || this.filters.material()));
  private readonly asked = computed(() => ({
    kind: this.filters.kind() || undefined,
    q: this.settled.value() || undefined,
    contentId: this.filters.material()?.id,
  }));

  protected readonly list = paged(
    () => ({ ...this.asked(), view: this.filters.view(), sort: this.filters.sort(), added: this.queue.added() }),
    ({ added, ...query }, cursor, signal) => ok(this.api.get('/v1/media', { params: { query: { ...query, cursor, limit: PAGE } }, signal })),
  );
  private readonly counts = resource({
    params: () => ({ ...this.asked(), added: this.queue.added() }),
    loader: ({ params: { added, ...query }, abortSignal }) => ok(this.api.get('/v1/media/counts', { params: { query }, signal: abortSignal })),
  });
  protected countOf = (view: MediaView) => (this.counts.hasValue() ? (this.counts.value()[view] ?? '') : '');

  /** The files on the screen that something uses. */
  private readonly used = resource({
    params: () => this.list.items().map(({ code }) => code),
    loader: ({ params: codes, abortSignal }) => this.removal.used(codes, abortSignal),
  });
  protected useOf = (code: string) => (this.used.hasValue() ? (this.used.value().has(code) ? 'W użyciu' : 'Nieużywany') : '');
  protected bare = ({ kind, alt }: Item) => kind === 'image' && !alt;
  protected stateOf(item: Item): string {
    if (item.status !== 'ready') return nameOf(MEDIA_STATES, item.status);
    return this.bare(item) ? 'Bez opisu' : this.useOf(item.code);
  }

  // The material is found by typing a part of its title.
  protected readonly materialText = linkedSignal(() => this.filters.material()?.title ?? '');
  private readonly materialQuery = debounced(() => this.materialText().trim(), 300);
  private readonly materialsFound = resource({
    params: () => this.materialQuery.value() ?? '',
    loader: async ({ params: q, abortSignal }) =>
      (await ok(this.api.get('/v1/materials/editorial/contents', { params: { query: { q: q || undefined, limit: 20 } }, signal: abortSignal }))).items.map(
        ({ id, versions }) => ({ id, title: titleOf(versions) }),
      ),
  });
  protected readonly materials = computed(() => (this.materialsFound.hasValue() ? this.materialsFound.value() : []));

  protected lookFor(text: string): void {
    const found = this.materials().find(({ title }) => title === text);
    if (found) this.filters.material.set(found);
    else if (!text) this.filters.material.set(null);
    this.materialText.set(text);
  }

  protected clear(): void {
    this.filters.query.set('');
    this.filters.kind.set('');
    this.filters.material.set(null);
    this.materialText.set('');
  }

  // Describing one after another: the images to go through, taken once, so that those left out do not come back.
  private readonly queueToFill = linkedSignal<string[] | null>(() => this.describe()?.split(',').filter(Boolean) ?? null);
  protected readonly selected = linkedSignal<string | null>(() => this.file() ?? this.describe()?.split(',')[0] ?? null);
  protected readonly index = computed(() => this.list.items().findIndex(({ code }) => code === this.selected()));
  protected readonly current = computed(() => this.list.items()[this.index()]);
  protected readonly toFill = computed(() => {
    const codes = this.queueToFill();
    const at = codes?.indexOf(this.selected() ?? '') ?? -1;
    return codes && at >= 0 ? codes.length - at - 1 : null;
  });

  protected readonly writable = computed(() => this.permissions.can('mediaWrite'));
  protected readonly removable = computed(() => this.permissions.can('mediaDelete'));
  protected readonly error = signal<unknown>(null);
  private readonly details = viewChild(MediaDetails);
  protected readonly zoomBox = viewChild.required<ElementRef<HTMLDialogElement>>('zoomed');

  async canLeave(): Promise<boolean> {
    return (await this.details()?.canLeave()) ?? true;
  }

  protected warn(event: Event): void {
    if (this.details()?.unsaved()) event.preventDefault();
  }

  protected async select(code: string): Promise<void> {
    if (code !== this.selected() && (await this.canLeave())) this.selected.set(code);
  }

  protected async step(by: -1 | 1): Promise<void> {
    const next = this.list.items()[this.index() + by];
    if (this.index() >= 0 && next) await this.select(next.code);
  }

  protected async close(): Promise<void> {
    if (!(await this.canLeave())) return;
    this.selected.set(null);
    this.queueToFill.set(null);
    // The same link can then be used again.
    if (this.file() || this.describe()) await this.router.navigate(['/media']);
  }

  protected async fill(): Promise<void> {
    this.error.set(null);
    try {
      const query = { ...this.asked(), view: 'undescribed', sort: this.filters.sort(), limit: MOST };
      const codes = (await ok(this.api.get('/v1/media', { params: { query } }))).items.map(({ code }) => code);
      if (!codes.length || !(await this.canLeave())) return;
      this.queueToFill.set(codes);
      this.selected.set(codes[0]);
    } catch (error) {
      this.error.set(error);
    }
  }

  protected async fillNext(): Promise<void> {
    const codes = this.queueToFill() ?? [];
    const next = codes[codes.indexOf(this.selected() ?? '') + 1];
    if (next) await this.select(next);
  }

  protected refresh(): void {
    this.list.reload();
    this.counts.reload();
  }

  // Marked files.
  protected readonly marked = signal<ReadonlySet<string>>(this.none);
  protected readonly removing = signal(false);
  private lastMarked = 0;

  /** With Shift everything from the last marked file to this one. */
  protected mark(at: number, on: boolean, range: boolean): void {
    const from = range ? Math.min(this.lastMarked, at) : at;
    const to = range ? Math.max(this.lastMarked, at) : at;
    const codes = this.list.items().slice(from, to + 1).map(({ code }) => code);
    this.marked.update(marked => new Set(on ? [...marked, ...codes] : [...marked].filter(code => !codes.includes(code))));
    this.lastMarked = at;
  }

  protected markAll(): void {
    this.marked.update(marked => new Set([...marked, ...this.list.items().map(({ code }) => code)]));
  }

  protected downloadMarked(): Promise<void> {
    return this.download([...this.marked()]);
  }

  protected async download(codes: readonly string[]): Promise<void> {
    this.error.set(null);
    try {
      for (const url of await Promise.all(codes.map(code => this.previews.download(code)))) {
        // Vimeo plays a file instead of giving it to keep, so it must not take the place of the panel.
        const link = Object.assign(document.createElement('a'), { href: url, target: '_blank', rel: 'noopener' });
        link.click();
      }
    } catch (error) {
      this.error.set(error);
    }
  }

  protected async removeMarked(): Promise<void> {
    const names = new Map(this.list.items().map(({ code, originalFileName }) => [code, originalFileName]));
    this.removing.set(true);
    this.error.set(null);
    try {
      const removed = await this.removal.remove([...this.marked()].map(code => ({ code, name: names.get(code) ?? code })));
      if (removed) this.forget(removed);
    } catch (error) {
      this.error.set(error);
    } finally {
      this.removing.set(false);
    }
  }

  protected forget(codes: readonly string[]): void {
    this.marked.update(marked => new Set([...marked].filter(code => !codes.includes(code))));
    if (codes.includes(this.selected() ?? '')) this.selected.set(null);
    this.refresh();
  }

  // New files, from the button or dropped anywhere.
  protected readonly dropping = signal(false);

  protected upload(field: HTMLInputElement): void {
    this.queue.add([...(field.files ?? [])]);
    field.value = '';
  }

  protected over(event: DragEvent): void {
    if (!this.writable() || !event.dataTransfer?.types.includes('Files')) return;
    event.preventDefault();
    this.dropping.set(true);
  }

  protected dropped(event: DragEvent): void {
    if (!this.dropping()) return;
    event.preventDefault();
    this.dropping.set(false);
    this.queue.add([...(event.dataTransfer?.files ?? [])]);
  }
}
