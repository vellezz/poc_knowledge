import { Component, debounced, inject, input, signal, viewChild } from '@angular/core';
import { Api, ok } from '../core/api';
import { MEDIA_KINDS, nameOf } from '../core/labels';
import { paged } from '../core/paged';
import { Dialog, Problem } from '../core/ui';
import { MediaThumb } from './media-thumb';
import { ACCEPTED, MediaUpload, type Owner } from './media-upload';

export interface PickedMedia {
  code: string;
  name: string;
  alt: string;
  caption: string;
}

/** A dialog that gives a file of one kind from the registry, or a new one just uploaded. */
@Component({
  selector: 'app-media-picker',
  imports: [Dialog, MediaThumb, Problem],
  template: `
    <app-dialog [title]="'Wybierz: ' + label()">
      @if (kind()) {
        <div class="row">
          <input #search class="grow" type="search" aria-label="Szukaj po nazwie pliku" placeholder="Szukaj po nazwie pliku" [value]="query()" (input)="query.set(search.value)" />
          <button type="button" class="primary" [disabled]="uploading()" (click)="file.click()">Wgraj nowy</button>
          <input #file type="file" hidden [accept]="accepted()" (change)="upload(file)" />
        </div>
        @if (uploading()) {
          <p role="status">Wgrywanie…{{ percent() === null ? '' : ' ' + percent() + '%' }}</p>
        }
        <app-problem [error]="error() ?? list.error()" />
        <div class="tiles">
          @for (item of list.items(); track item.code) {
            <button type="button" class="tile" [disabled]="uploading()" (click)="choose(item.code, item.originalFileName)">
              <app-media-thumb [code]="item.code" [kind]="item.kind" [status]="item.status" />
              <strong>{{ item.originalFileName }}</strong>
            </button>
          } @empty {
            <p class="muted">{{ list.loading() ? 'Wczytywanie…' : 'Brak plików.' }}</p>
          }
        </div>
        @if (list.hasMore()) {
          <button type="button" [disabled]="list.loadingMore()" (click)="list.more()">Pokaż więcej</button>
        }
      }
    </app-dialog>
  `,
})
export class MediaPicker {
  readonly owner = input<Owner>(null);
  readonly language = input('pl');

  private readonly api = inject(Api);
  private readonly uploads = inject(MediaUpload);
  private readonly dialog = viewChild.required(Dialog);
  private answer: ((picked: PickedMedia | null) => void) | null = null;

  protected readonly kind = signal('');
  protected readonly query = signal('');
  private readonly settled = debounced(this.query, 300);
  protected readonly uploading = signal(false);
  protected readonly percent = signal<number | null>(null);
  protected readonly error = signal<unknown>(null);

  protected readonly list = paged(
    () => ({ kind: this.kind(), q: this.settled.value() || undefined }),
    async ({ kind, q }, cursor, signal) =>
      kind ? ok(this.api.get('/v1/media', { params: { query: { kind, q, cursor, limit: 24 } }, signal })) : { items: [] },
  );

  protected label = () => nameOf(MEDIA_KINDS, this.kind()).toLowerCase();
  protected accepted = () => ACCEPTED[this.kind()] ?? '';

  pick(kind: string): Promise<PickedMedia | null> {
    if (this.kind() === kind) this.list.reload();
    this.kind.set(kind);
    this.query.set('');
    this.error.set(null);
    return new Promise(resolve => {
      this.answer = resolve;
      this.dialog().open(() => this.finish(null));
    });
  }

  protected async choose(code: string, name: string): Promise<void> {
    try {
      const { texts } = await ok(this.api.get('/v1/media/{code}', { params: { path: { code } } }));
      const own = texts.find(text => text.language === this.language());
      this.finish({ code, name, alt: own?.alt ?? '', caption: own?.caption ?? '' });
      this.dialog().close();
    } catch (error) {
      this.error.set(error);
    }
  }

  protected async upload(field: HTMLInputElement): Promise<void> {
    const file = field.files?.[0];
    field.value = '';
    if (!file) return;
    this.uploading.set(true);
    this.error.set(null);
    try {
      const code = await this.uploads.upload(file, this.owner(), percent => this.percent.set(percent));
      this.finish({ code, name: file.name, alt: '', caption: '' });
      this.dialog().close();
    } catch (error) {
      this.error.set(error);
    } finally {
      this.uploading.set(false);
    }
  }

  private finish(picked: PickedMedia | null): void {
    this.answer?.(picked);
    this.answer = null;
  }
}
