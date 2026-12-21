import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, type ElementRef, inject, input, linkedSignal, resource, signal, viewChild } from '@angular/core';
import { debounced } from '../../../shared/debounced';
import { form, FormField } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { ok } from '../../../core/api';
import { Icon } from '../../../shared/icon/icon';
import { MEDIA_STATES, nameOf, shortDay, titleOf, today } from '../../../shared/labels';
import { ListFilters, type MediaView } from '../../../core/list-filters';
import { paged } from '../../../shared/paged';
import { Permissions } from '../../../core/permissions';
import { Problem } from '../../../shared/problem/problem';
import { extensionsOf } from '../file-types';
import { MediaBulk } from '../media-bulk/media-bulk';
import { MediaDetails } from '../media-details/media-details';
import { MediaPreviews } from '../media-previews';
import { MediaRemoval } from '../media-removal';
import { MediaThumb } from '../media-thumb/media-thumb';
import { UploadQueue } from '../upload-queue';
import { mediaList, type MediaListItem } from '../../../api/generated';
import { contentsListResource, mediaCountResource, mediaLabelsResource } from '../../../api/generated/@angular/common.gen';
import { FileSize } from '../../../shared/pipes/file-size';
import { LongDay } from '../../../shared/pipes/long-day';
import { PlayTime } from '../../../shared/pipes/play-time';

type Item = MediaListItem;

const PAGE = 40;
/** The most files one answer of the service has. */
const MOST = 100;

const VIEWS: [MediaView, string][] = [
  ['all', 'Wszystkie'],
  ['undescribed', 'Bez opisu'],
  ['unused', 'Nieużywane'],
  ['preparing', 'W przygotowaniu'],
  ['expired', 'Po terminie praw'],
  ['bin', 'Kosz'],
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

/** The storage hands a file out to be saved; a frame out of sight takes each one, where a browser would open only the first of several tabs. */
function saveFrom(url: string): void {
  const frame = Object.assign(document.createElement('iframe'), { src: url, hidden: true });
  document.body.append(frame);
  setTimeout(() => frame.remove(), 60_000);
}

@Component({
  selector: 'app-media-screen',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, Problem, MediaThumb, MediaDetails, MediaBulk, Icon, FileSize, LongDay, PlayTime, FormField],
  host: {
    '(window:beforeunload)': 'warn($event)',
    '(dragover)': 'over($event)',
    '(dragleave)': 'dropping.set(false)',
    '(drop)': 'dropped($event)',
  },
  templateUrl: './media-screen.html',
  styleUrl: './media-screen.scss',
})
export class MediaScreen {
  /** A file to show at once. */
  readonly file = input<string>();
  /** Images to describe one after another. */
  readonly describe = input<string>();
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

  protected readonly filters = inject(ListFilters).media;
  protected readonly fields = { query: form(this.filters.query), kind: form(this.filters.kind), label: form(this.filters.label), sort: form(this.filters.sort) };
  private readonly settled = debounced(() => this.filters.query().trim(), 300);
  protected readonly filtered = computed(() => !!(this.filters.query() || this.filters.kind() || this.filters.label() || this.filters.material()));
  /** The files of the bin: they can only come back or go for good. */
  protected readonly bin = computed(() => this.filters.view() === 'bin');
  private readonly asked = computed(() => ({
    kind: this.filters.kind() || undefined,
    q: this.settled.value() || undefined,
    label: this.filters.label() || undefined,
    contentId: this.filters.material()?.id,
  }));

  protected readonly list = paged(
    () => ({ ...this.asked(), view: this.filters.view(), sort: this.filters.sort() }),
    (query, cursor, signal) => ok(mediaList({ query: { ...query, cursor, limit: PAGE }, signal })),
    // A file added is read into the list where it stands, without folding the list back to its first page.
    () => this.queue.added(),
  );
  /** Counted again after every file added. */
  private readonly counts = mediaCountResource(() => {
    this.queue.added();
    return { query: this.asked() };
  });
  protected countOf = (view: MediaView) => (this.counts.hasValue() ? (this.counts.value()[view] ?? '') : '');

  private readonly labelsInUse = mediaLabelsResource(() => ({}));
  protected readonly labels = computed(() => (this.labelsInUse.hasValue() ? this.labelsInUse.value() : []));

  /** The files on the screen that something uses. */
  private readonly used = resource({
    params: () => (this.bin() ? undefined : this.list.items().map(({ code }) => code)),
    loader: ({ params: codes, abortSignal }) => this.removal.used(codes, abortSignal),
  });
  protected useOf = (code: string) => (this.used.hasValue() ? (this.used.value().has(code) ? 'W użyciu' : 'Nieużywany') : '');
  protected bare = ({ kind, alt }: Item) => kind === 'image' && !alt;
  protected late = ({ rightsExpireOn }: Item) => !!rightsExpireOn && rightsExpireOn < today();
  protected stateOf(item: Item): string {
    if (item.deletedAt) return `W koszu od ${shortDay(item.deletedAt)}`;
    if (item.status !== 'ready') return nameOf(MEDIA_STATES, item.status);
    if (this.late(item)) return 'Prawa wygasły';
    return this.bare(item) ? 'Bez opisu' : this.useOf(item.code);
  }

  // The material is found by typing a part of its title.
  protected readonly materialText = linkedSignal(() => this.filters.material()?.title ?? '');
  private readonly materialQuery = debounced(() => this.materialText().trim(), 300);
  private readonly materialsFound = contentsListResource(() => ({ query: { q: this.materialQuery.value() || undefined, limit: 20 } }));
  protected readonly materials = computed(() =>
    (this.materialsFound.hasValue() ? this.materialsFound.value().items : []).map(({ id, versions }) => ({ id, title: titleOf(versions) })),
  );

  protected lookFor(text: string): void {
    const found = this.materials().find(({ title }) => title === text);
    if (found) this.filters.material.set(found);
    else if (!text) this.filters.material.set(null);
    this.materialText.set(text);
  }

  protected clear(): void {
    this.filters.query.set('');
    this.filters.kind.set('');
    this.filters.label.set('');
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
    if (code === this.selected() || !(await this.canLeave())) return;
    this.bulk.set(false);
    this.selected.set(code);
  }

  protected async show(view: MediaView): Promise<void> {
    if (view === this.filters.view() || !(await this.canLeave())) return;
    this.selected.set(null);
    this.filters.view.set(view);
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
      const codes = (await ok(mediaList({ query }))).items.map(({ code }) => code);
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
    this.labelsInUse.reload();
  }

  // Marked files.
  /** A change of the view or of the filters takes the marks away: a file that is no longer on the screen must not be changed with the others. */
  protected readonly marked = linkedSignal<unknown, ReadonlySet<string>>({ source: () => ({ view: this.filters.view(), ...this.asked() }), computation: () => this.none });
  protected readonly markedCodes = computed(() => [...this.marked()]);
  protected readonly removing = signal(false);
  /** Labels and rights of the marked files, in place of the details of one file. */
  protected readonly bulk = linkedSignal<MediaView, boolean>({ source: this.filters.view, computation: () => false });
  /** What has just gone into the bin, so that it can be taken back at once. */
  protected readonly binned = linkedSignal<MediaView, { codes: string[]; kept: number } | null>({ source: this.filters.view, computation: () => null });
  private lastMarked = 0;

  /** With Shift everything from the last marked file to this one. */
  protected mark(at: number, on: boolean, range: boolean): void {
    const from = range ? Math.min(this.lastMarked, at) : at;
    const to = range ? Math.max(this.lastMarked, at) : at;
    const codes = this.list.items().slice(from, to + 1).map(({ code }) => code);
    this.marked.update(marked => new Set(on ? [...marked, ...codes] : [...marked].filter(code => !codes.includes(code))));
    this.lastMarked = at;
  }

  /** A file of the bin has no details: pressing it marks it. */
  protected press(item: Item, at: number): void {
    if (this.bin()) this.mark(at, !this.marked().has(item.code), false);
    else void this.select(item.code);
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
      const urls = await Promise.all(codes.map(code => this.previews.download(code)));
      // Vimeo plays a file instead of giving it to keep, so it gets a tab and must not take the place of the panel.
      const played = urls.filter(url => new URL(url).hostname.endsWith('vimeo.com'));
      for (const url of urls) {
        if (played.includes(url)) Object.assign(document.createElement('a'), { href: url, target: '_blank', rel: 'noopener' }).click();
        else saveFrom(url);
      }
      if (played.length > 1) this.error.set('Filmy otwierają się w osobnych kartach, a przeglądarka mogła zatrzymać kolejne. Pobierz je pojedynczo.');
    } catch (error) {
      this.error.set(error);
    }
  }

  protected async changeMarked(): Promise<void> {
    if (!(await this.canLeave())) return;
    this.selected.set(null);
    this.bulk.set(true);
  }

  protected binMarked(): Promise<void> {
    return this.act(async () => this.intoBin(await this.removal.bin(this.markedCodes())));
  }

  /** A file put into the bin from its details. */
  protected binnedOne(code: string): void {
    this.intoBin({ binned: [code], kept: 0 });
  }

  protected takeBack(): Promise<void> {
    const codes = this.binned()?.codes ?? [];
    return this.act(async () => {
      await this.removal.restore(codes);
      this.binned.set(null);
      this.refresh();
    });
  }

  protected restoreMarked(): Promise<void> {
    return this.act(async () => {
      const codes = this.markedCodes();
      await this.removal.restore(codes);
      this.forget(codes);
    });
  }

  protected purgeMarked(): Promise<void> {
    return this.act(async () => {
      const codes = this.markedCodes();
      if (await this.removal.purge(codes)) this.forget(codes);
    });
  }

  private intoBin({ binned, kept }: { binned: string[]; kept: number }): void {
    this.binned.set({ codes: binned, kept });
    this.forget(binned);
  }

  private async act(work: () => Promise<void>): Promise<void> {
    this.removing.set(true);
    this.error.set(null);
    try {
      await work();
    } catch (error) {
      this.error.set(error);
      this.refresh();
    } finally {
      this.removing.set(false);
    }
  }

  private forget(codes: readonly string[]): void {
    this.marked.update(marked => new Set([...marked].filter(code => !codes.includes(code))));
    if (codes.includes(this.selected() ?? '')) this.selected.set(null);
    if (!this.marked().size) this.bulk.set(false);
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
