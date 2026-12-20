import { computed, inject, Injectable, signal } from '@angular/core';
import { Api, ok } from '../../core/api';
import { messageFrom } from '../../core/api-error';
import { kindOf, refusalOf } from './file-types';
import { MediaUpload } from './media-upload';

const AT_ONCE = 3;

export interface Upload {
  id: number;
  file: File;
  kind: string;
  state: 'waiting' | 'going' | 'done' | 'refused' | 'same';
  percent: number | null;
  /** Why the file was refused. */
  why: string;
  /** The added file, or the one that is already there. */
  code: string;
  /** Added although a file like this is already there. */
  anyway: boolean;
}

/** Files being added to the library; it goes on also after the user leaves the screen of the media. */
@Injectable({ providedIn: 'root' })
export class UploadQueue {
  private readonly api = inject(Api);
  private readonly media = inject(MediaUpload);
  private readonly stops = new Map<number, AbortController>();
  private last = 0;

  private readonly list = signal<readonly Upload[]>([]);
  readonly uploads = this.list.asReadonly();
  readonly left = computed(() => this.list().filter(({ state }) => state === 'waiting' || state === 'going').length);
  /** Grows with every file added, so that lists know to read again. */
  readonly added = signal(0);

  add(files: readonly File[]): void {
    const taken = files.map((file): Upload => {
      const why = refusalOf(file) ?? '';
      return { id: ++this.last, file, kind: kindOf(file) ?? '', state: why ? 'refused' : 'waiting', percent: null, why, code: '', anyway: false };
    });
    this.list.update(list => [...list, ...taken]);
    this.next();
  }

  addAnyway(id: number): void {
    this.change(id, { state: 'waiting', anyway: true });
    this.next();
  }

  drop(id: number): void {
    this.stops.get(id)?.abort();
    this.list.update(list => list.filter(upload => upload.id !== id));
  }

  clear(): void {
    this.list.set([]);
  }

  private next(): void {
    const free = AT_ONCE - this.stops.size;
    for (const upload of this.list().filter(({ state }) => state === 'waiting').slice(0, free)) void this.run(upload);
  }

  private async run({ id, file, kind, anyway }: Upload): Promise<void> {
    const stop = new AbortController();
    this.stops.set(id, stop);
    this.change(id, { state: 'going' });
    try {
      const same = anyway ? undefined : await this.same(file, kind, stop.signal);
      if (same) {
        this.change(id, { state: 'same', code: same });
      } else {
        const code = await this.media.upload(file, null, percent => this.change(id, { percent }), stop.signal);
        this.change(id, { state: 'done', code });
        this.added.update(count => count + 1);
      }
    } catch (error) {
      this.change(id, { state: 'refused', why: messageFrom(error) }); // one that was given up is no longer on the list
    } finally {
      this.stops.delete(id);
      this.next();
    }
  }

  /** A file of the same kind and of exactly the same size is taken for the same one; the user decides. */
  private async same(file: File, kind: string, signal: AbortSignal): Promise<string | undefined> {
    const { items } = await ok(this.api.get('/v1/media', { params: { query: { kind, sizeBytes: file.size, limit: 1 } }, signal }));
    return items[0]?.code;
  }

  private change(id: number, change: Partial<Upload>): void {
    this.list.update(list => list.map(upload => (upload.id === id ? { ...upload, ...change } : upload)));
  }
}
