import { inject, Injectable } from '@angular/core';
import { Api, ok, type Schemas } from '../core/api';

export type ResolvedMedia = Schemas['ResolvedMedia'];
type Purpose = 'view' | 'download';
type Batch = Map<string, PromiseWithResolvers<ResolvedMedia | null>>;

const BATCH_DELAY_MS = 20;
const BATCH_SIZE = 50;
const EXPIRY_MARGIN_MS = 30_000;

/** Temporary addresses of files for previews; those asked for together travel in one call. */
@Injectable({ providedIn: 'root' })
export class MediaPreviews {
  private readonly api = inject(Api);
  private readonly known = new Map<string, Promise<ResolvedMedia | null>>();
  private readonly waiting = new Map<Purpose, Batch>();

  /** Null when the file does not exist or is not ready yet. */
  get(code: string, kind: string): Promise<ResolvedMedia | null> {
    // A video plays as a plain MP4: the stream of Vimeo needs a player library.
    const purpose: Purpose = kind === 'video' || kind === 'audio' ? 'download' : 'view';
    const key = `${purpose}:${code}`;
    const known = this.known.get(key);
    if (known) return known;

    const answer = this.enqueue(purpose, code);
    this.known.set(key, answer);
    const forget = () => this.known.delete(key);
    answer.then(media => {
      const left = media ? Date.parse(media.expiresAt) - Date.now() - EXPIRY_MARGIN_MS : 0;
      setTimeout(forget, Math.max(0, Math.min(left, 3_600_000)));
    }, forget);
    return answer;
  }

  private enqueue(purpose: Purpose, code: string): Promise<ResolvedMedia | null> {
    let batch = this.waiting.get(purpose);
    if (!batch || batch.size >= BATCH_SIZE) {
      const started: Batch = new Map();
      batch = started;
      this.waiting.set(purpose, started);
      setTimeout(() => this.send(purpose, started), BATCH_DELAY_MS);
    }
    const waiting = Promise.withResolvers<ResolvedMedia | null>();
    batch.set(code, waiting);
    return waiting.promise;
  }

  private async send(purpose: Purpose, batch: Batch): Promise<void> {
    if (this.waiting.get(purpose) === batch) this.waiting.delete(purpose);
    try {
      const { items } = await ok(this.api.post('/v1/media/resolve', { body: { codes: [...batch.keys()], language: 'pl', purpose } }));
      for (const [code, waiting] of batch) waiting.resolve(items.find(item => item.code === code) ?? null);
    } catch (error) {
      for (const waiting of batch.values()) waiting.reject(error);
    }
  }
}
