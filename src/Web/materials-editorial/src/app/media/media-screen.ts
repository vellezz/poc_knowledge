import { Component, computed, debounced, inject, resource, signal, viewChild } from '@angular/core';
import { Api, ok, type Schemas } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { fileSize, MEDIA_KINDS } from '../core/labels';
import { ListFilters } from '../core/list-filters';
import { paged } from '../core/paged';
import { Permissions } from '../core/permissions';
import { Problem } from '../core/ui';
import { MediaDetails } from './media-details';
import { MediaThumb } from './media-thumb';
import { ACCEPTED, MediaUpload } from './media-upload';

/** As many codes as the service takes in one question. */
const CODES_AT_ONCE = 100;

@Component({
  selector: 'app-media-screen',
  imports: [Problem, MediaThumb, MediaDetails],
  host: { '(window:beforeunload)': 'warn($event)' },
  template: `
    <main class="screen">
      <div class="row between">
        <div>
          <h1>Media</h1>
          <p class="muted">Pliki używane w materiałach i kursach. Teksty pliku są wspólne dla wszystkich miejsc, w których go użyto.</p>
        </div>
        @if (writable()) {
          <button type="button" class="primary" [disabled]="uploading()" (click)="file.click()">Wgraj plik</button>
        }
        <input #file type="file" hidden [accept]="accepted" (change)="upload(file)" />
      </div>
      @if (uploading()) {
        <p class="comment" role="status">Wgrywanie…{{ percent() === null ? '' : ' ' + percent() + '%' }} Nie zamykaj panelu.</p>
      }
      <app-problem [error]="error() ?? list.error()" />
      <div class="row wrap">
        <div class="row wrap" role="group" aria-label="Rodzaj">
          <button type="button" class="chip" [attr.aria-pressed]="kind() === ''" (click)="kind.set('')">Wszystkie</button>
          @for (option of kinds; track option[0]) {
            <button type="button" class="chip" [attr.aria-pressed]="kind() === option[0]" (click)="kind.set(option[0])">{{ option[1] }}</button>
          }
        </div>
        <input #search class="grow" type="search" aria-label="Szukaj po nazwie pliku" placeholder="Szukaj po nazwie pliku" [value]="query()" (input)="query.set(search.value)" />
      </div>
      <div class="media">
        <div class="media-main">
          <div class="tiles">
            @for (item of list.items(); track item.code) {
              <button type="button" class="tile" [attr.aria-pressed]="selected() === item.code" (click)="select(item.code)">
                <app-media-thumb [code]="item.code" [kind]="item.kind" [status]="item.status" />
                <strong>{{ item.originalFileName }}</strong>
                <small class="muted">{{ size(item.sizeBytes) }}</small>
                @if (undescribed(item); as languages) {
                  <span><span class="badge stale">Brak opisu: {{ languages }}</span></span>
                }
                @if (unused(item.code)) {
                  <span><span class="badge none">Nieużywany</span></span>
                }
              </button>
            } @empty {
              <p class="muted">{{ list.loading() ? 'Wczytywanie…' : 'Brak plików.' }}</p>
            }
          </div>
          @if (list.hasMore()) {
            <button type="button" [disabled]="list.loadingMore()" (click)="list.more()">Pokaż więcej</button>
          }
        </div>
        @if (selected(); as code) {
          <aside class="card"><app-media-details [code]="code" (changedFile)="list.reload()" (deleted)="selected.set(null); list.reload()" /></aside>
        }
      </div>
    </main>
  `,
})
export class MediaScreen {
  private readonly api = inject(Api);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);
  private readonly uploads = inject(MediaUpload);

  protected readonly kinds = Object.entries(MEDIA_KINDS);
  protected readonly accepted = Object.values(ACCEPTED).join(',');
  protected size = fileSize;

  private readonly filters = inject(ListFilters).media;
  protected readonly kind = this.filters.kind;
  protected readonly query = this.filters.query;
  private readonly settled = debounced(this.query, 300);
  protected readonly selected = signal<string | null>(null);
  protected readonly uploading = signal(false);
  protected readonly percent = signal<number | null>(null);
  protected readonly error = signal<unknown>(null);

  protected readonly list = paged(
    () => ({ kind: this.kind() || undefined, q: this.settled.value() || undefined }),
    (filter, cursor, signal) => ok(this.api.get('/v1/media', { params: { query: { ...filter, cursor, limit: 24 } }, signal })),
  );

  /** The files on the screen that something uses. */
  private readonly used = resource({
    params: () => this.list.items().map(({ code }) => code),
    loader: async ({ params: codes, abortSignal }) => {
      const parts = Array.from({ length: Math.ceil(codes.length / CODES_AT_ONCE) }, (_, at) => codes.slice(at * CODES_AT_ONCE, (at + 1) * CODES_AT_ONCE));
      const answers = await Promise.all(
        parts.map(part => ok(this.api.get('/v1/materials/editorial/where-used/media', { params: { query: { codes: part } }, signal: abortSignal }))),
      );
      return new Set(answers.flatMap(({ items }) => items));
    },
  });
  protected unused = (code: string) => this.used.hasValue() && !this.used.value().has(code);

  /** Languages an image has no alternative text in. */
  protected undescribed({ kind, altLanguages }: Schemas['MediaListItem']): string {
    if (kind !== 'image' || !this.dictionaries.languages.hasValue()) return '';
    const missing = this.dictionaries.languages.value().filter(({ code }) => !altLanguages.includes(code));
    return missing.map(({ code }) => code.toUpperCase()).join(', ');
  }

  protected readonly writable = computed(() => this.permissions.can('mediaWrite'));
  private readonly details = viewChild(MediaDetails);

  async canLeave(): Promise<boolean> {
    return (await this.details()?.canLeave()) ?? true;
  }

  protected async select(code: string): Promise<void> {
    if (code !== this.selected() && (await this.canLeave())) this.selected.set(code);
  }

  protected warn(event: Event): void {
    if (this.details()?.unsaved()) event.preventDefault();
  }

  protected async upload(field: HTMLInputElement): Promise<void> {
    const file = field.files?.[0];
    field.value = '';
    if (!file || !(await this.canLeave())) return;
    this.uploading.set(true);
    this.error.set(null);
    try {
      this.selected.set(await this.uploads.upload(file, null, percent => this.percent.set(percent)));
      this.list.reload();
    } catch (error) {
      this.error.set(error);
    } finally {
      this.uploading.set(false);
    }
  }
}
