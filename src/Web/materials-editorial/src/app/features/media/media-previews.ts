import { Injectable, signal } from '@angular/core';
import { ok } from '../../core/api';
import { mediaResolve, type ResolvedMedia } from '../../api/generated';

export type { ResolvedMedia };
type Purpose = 'view' | 'download';
type Batch = Map<string, PromiseWithResolvers<ResolvedMedia | null>>;
/** What is asked for and whether the bin is looked into: files asked for alike travel together. */
type Channel = `${Purpose}${'' | '+bin'}`;

const BATCH_DELAY_MS = 20;
const BATCH_SIZE = 50;
const EXPIRY_MARGIN_MS = 30_000;

/** Temporary addresses of files for previews; those asked for together travel in one call. */
@Injectable({ providedIn: 'root' })
export class MediaPreviews {
  private readonly known = new Map<string, Promise<ResolvedMedia | null>>();
  private readonly waiting = new Map<Channel, Batch>();
  private readonly replaced = signal<Readonly<Record<string, number>>>({});

  /** Changes when another file was put under the code; read it where a preview depends on it. */
  versionOf = (code: string) => this.replaced()[code] ?? 0;

  /** Another file is under the code now. */
  forget(code: string): void {
    this.known.delete(`view:${code}`);
    this.known.delete(`download:${code}`);
    this.replaced.update(counts => ({ ...counts, [code]: (counts[code] ?? 0) + 1 }));
  }

  /** An address that gives the file to keep. */
  async download(code: string): Promise<string> {
    const media = await this.known.get(`download:${code}`) ?? (await this.enqueue('download', code));
    if (!media) throw new Error('Tego pliku nie można teraz pobrać.');
    return media.url;
  }

  /** Null when the file does not exist or is not ready yet; a file of the bin is found only with `binned`. */
  get(code: string, kind: string, binned = false): Promise<ResolvedMedia | null> {
    // A video plays as a plain MP4: the stream of Vimeo needs a player library.
    const purpose: Purpose = kind === 'video' || kind === 'audio' ? 'download' : 'view';
    const channel: Channel = `${purpose}${binned ? '+bin' : ''}`;
    const key = `${channel}:${code}`;
    const known = this.known.get(key);
    if (known) return known;

    const answer = this.enqueue(channel, code);
    this.known.set(key, answer);
    const forget = () => this.known.delete(key);
    answer.then(media => {
      const left = media ? Date.parse(media.expiresAt) - Date.now() - EXPIRY_MARGIN_MS : 0;
      setTimeout(forget, Math.max(0, Math.min(left, 3_600_000)));
    }, forget);
    return answer;
  }

  private enqueue(channel: Channel, code: string): Promise<ResolvedMedia | null> {
    let batch = this.waiting.get(channel);
    if (!batch || batch.size >= BATCH_SIZE) {
      const started: Batch = new Map();
      batch = started;
      this.waiting.set(channel, started);
      setTimeout(() => this.send(channel, started), BATCH_DELAY_MS);
    }
    const waiting = Promise.withResolvers<ResolvedMedia | null>();
    batch.set(code, waiting);
    return waiting.promise;
  }

  private async send(channel: Channel, batch: Batch): Promise<void> {
    if (this.waiting.get(channel) === batch) this.waiting.delete(channel);
    try {
      const [purpose, bin] = channel.split('+');
      const { items } = await ok(mediaResolve({ body: { codes: [...batch.keys()], language: 'pl', purpose, withBin: !!bin } }));
      for (const [code, waiting] of batch) waiting.resolve(items.find(item => item.code === code) ?? null);
    } catch (error) {
      for (const waiting of batch.values()) waiting.reject(error);
    }
  }
}
