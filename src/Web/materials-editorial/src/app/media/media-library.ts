import { Component, computed, debounced, inject, input, linkedSignal, output, signal } from '@angular/core';
import { Api, ok, type Schemas } from '../core/api';
import { MEDIA_KINDS, nameOf } from '../core/labels';
import { paged } from '../core/paged';
import { Problem } from '../core/ui';
import { MediaThumb } from './media-thumb';
import { extensionsOf } from './file-types';
import { MediaUpload, type Owner } from './media-upload';

export interface PickedMedia {
  code: string;
  name: string;
  alt: string;
  caption: string;
}

type Listed = Pick<Schemas['MediaListItem'], 'code' | 'originalFileName'>;

const HEADINGS: Record<string, string> = { image: 'Wybierz obraz', video: 'Wybierz wideo', audio: 'Wybierz nagranie', attachment: 'Wybierz plik' };

/** Files of one kind to choose from, on the right of what is being edited; new ones can be added on the spot. */
@Component({
  selector: 'app-media-library',
  imports: [MediaThumb, Problem],
  host: { class: 'shelf' },
  template: `
    <header>
      <div class="row between">
        <h2>{{ heading() }}</h2>
        <button type="button" (click)="picked.emit([])">Anuluj</button>
      </div>
      <input #search type="search" aria-label="Szukaj pliku" placeholder="Szukaj po nazwie i opisie" [value]="query()" (input)="query.set(search.value)" />
      <div class="row">
        <button type="button" [disabled]="uploading()" (click)="file.click()">Wgraj z dysku</button>
        <input #file type="file" hidden [accept]="accepted()" [multiple]="many()" (change)="upload(file)" />
        @if (many()) {
          <button type="button" class="primary" [disabled]="!chosen().length || uploading()" (click)="choose(chosen())">Dodaj zaznaczone ({{ chosen().length }})</button>
        }
      </div>
      @if (uploading()) {
        <p role="status">Wgrywanie…{{ percent() === null ? '' : ' ' + percent() + '%' }}</p>
      }
    </header>
    <div class="found">
      <app-problem [error]="error() ?? list.error()" />
      <div class="tiles">
        @for (item of list.items(); track item.code) {
          <button type="button" class="tile" [disabled]="uploading()" [attr.aria-pressed]="many() ? isChosen(item.code) : null" (click)="press(item)">
            <app-media-thumb [code]="item.code" [kind]="item.kind" [status]="item.status" />
            <b>{{ item.originalFileName }}</b>
          </button>
        } @empty {
          <p class="soft">{{ list.loading() ? 'Wczytywanie…' : 'Nie ma takiego pliku. Możesz wgrać go z dysku.' }}</p>
        }
      </div>
      @if (list.hasMore()) {
        <button type="button" [disabled]="list.loadingMore()" (click)="list.more()">Pokaż więcej</button>
      }
    </div>
  `,
})
export class MediaLibrary {
  readonly kind = input.required<string>();
  readonly many = input(false);
  readonly owner = input<Owner>(null);
  readonly language = input('pl');
  /** The chosen files; none when the choice was given up. */
  readonly picked = output<PickedMedia[]>();

  private readonly api = inject(Api);
  private readonly uploads = inject(MediaUpload);

  protected readonly query = signal('');
  private readonly settled = debounced(this.query, 300);
  protected readonly chosen = linkedSignal<string, Listed[]>({ source: this.kind, computation: () => [] });
  protected readonly uploading = signal(false);
  protected readonly percent = signal<number | null>(null);
  protected readonly error = signal<unknown>(null);

  protected readonly heading = computed(() => (this.many() ? 'Wybierz obrazy' : (HEADINGS[this.kind()] ?? nameOf(MEDIA_KINDS, this.kind()))));
  protected readonly accepted = computed(() => extensionsOf(this.kind()));
  protected readonly list = paged(
    () => ({ kind: this.kind(), q: this.settled.value().trim() || undefined }),
    (filter, cursor, signal) => ok(this.api.get('/v1/media', { params: { query: { ...filter, cursor, limit: 24 } }, signal })),
  );

  protected isChosen = (code: string) => this.chosen().some(file => file.code === code);

  protected press(file: Listed): void {
    if (!this.many()) void this.choose([file]);
    else this.chosen.update(files => (this.isChosen(file.code) ? files.filter(({ code }) => code !== file.code) : [...files, file]));
  }

  protected async choose(files: readonly Listed[]): Promise<void> {
    try {
      this.picked.emit(await Promise.all(files.map(file => this.described(file))));
    } catch (error) {
      this.error.set(error);
    }
  }

  private async described({ code, originalFileName }: Listed): Promise<PickedMedia> {
    const { texts } = await ok(this.api.get('/v1/media/{code}', { params: { path: { code } } }));
    const own = texts.find(text => text.language === this.language());
    return { code, name: originalFileName, alt: own?.alt ?? '', caption: own?.caption ?? '' };
  }

  protected async upload(field: HTMLInputElement): Promise<void> {
    const files = [...(field.files ?? [])];
    field.value = '';
    if (!files.length) return;
    this.uploading.set(true);
    this.error.set(null);
    const added: Listed[] = [];
    try {
      for (const file of files) {
        added.push({ code: await this.uploads.upload(file, this.owner(), percent => this.percent.set(percent)), originalFileName: file.name });
      }
      await this.choose([...this.chosen(), ...added]);
    } catch (error) {
      // What has been uploaded so far can still be chosen.
      this.chosen.update(chosen => [...chosen, ...added]);
      this.error.set(error);
      this.list.reload();
    } finally {
      this.uploading.set(false);
    }
  }
}
