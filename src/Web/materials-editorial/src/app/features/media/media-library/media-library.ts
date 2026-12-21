import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { debounced } from '../../../shared/debounced';
import { form, FormField } from '@angular/forms/signals';
import { ok } from '../../../core/api';
import { MEDIA_KINDS, nameOf } from '../../../shared/labels';
import { paged } from '../../../shared/paged';
import { Problem } from '../../../shared/problem/problem';
import { MediaThumb } from '../media-thumb/media-thumb';
import { extensionsOf } from '../file-types';
import { MediaUpload, type Owner } from '../media-upload';
import { mediaGet, mediaList, type MediaListItem } from '../../../api/generated';

export interface PickedMedia {
  code: string;
  name: string;
  alt: string;
  caption: string;
}

type Listed = Pick<MediaListItem, 'code' | 'originalFileName'>;

const HEADINGS: Record<string, string> = { image: 'Wybierz obraz', video: 'Wybierz wideo', audio: 'Wybierz nagranie', attachment: 'Wybierz plik' };

/** Files of one kind to choose from, on the right of what is being edited; new ones can be added on the spot. */
@Component({
  selector: 'app-media-library',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, MediaThumb, Problem, FormField],
  host: { class: 'shelf' },
  templateUrl: './media-library.html',
})
export class MediaLibrary {
  readonly kind = input.required<string>();
  readonly many = input(false);
  readonly owner = input<Owner>(null);
  readonly language = input('pl');
  /** The chosen files; none when the choice was given up. */
  readonly picked = output<PickedMedia[]>();
  private readonly uploads = inject(MediaUpload);

  protected readonly query = signal('');
  protected readonly fields = { query: form(this.query) };
  private readonly settled = debounced(this.query, 300);
  protected readonly chosen = linkedSignal<string, Listed[]>({ source: this.kind, computation: () => [] });
  protected readonly uploading = signal(false);
  protected readonly percent = signal<number | null>(null);
  protected readonly error = signal<unknown>(null);

  protected readonly heading = computed(() => (this.many() ? 'Wybierz obrazy' : (HEADINGS[this.kind()] ?? nameOf(MEDIA_KINDS, this.kind()))));
  protected readonly accepted = computed(() => extensionsOf(this.kind()));
  protected readonly list = paged(
    () => ({ kind: this.kind(), q: this.settled.value().trim() || undefined }),
    (filter, cursor, signal) => ok(mediaList({ query: { ...filter, cursor, limit: 24 }, signal })),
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
    const { texts } = await ok(mediaGet({ path: { code } }));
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
