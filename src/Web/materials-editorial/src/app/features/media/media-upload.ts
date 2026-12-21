import { inject, Injectable } from '@angular/core';
import { ok, Uploads } from '../../core/api';
import { typed } from './file-types';
import { mediaRegisterVideo, type MediaSummary } from '../../api/generated';

/** The material or course a file is uploaded for; it decides the folder of the file. */
export type Owner = { contentId: string } | { courseId: string } | null;

@Injectable({ providedIn: 'root' })
export class MediaUpload {
  private readonly uploads = inject(Uploads);

  /** Puts a file into the registry and returns its code. A video goes from the browser straight to Vimeo. */
  async upload(given: File, owner: Owner, progress: (percent: number | null) => void, signal?: AbortSignal): Promise<string> {
    const file = typed(given);
    progress(null);
    const durationSeconds = await playTimeOf(file);
    signal?.throwIfAborted(); // given up while the file was being looked into
    if (!file.type.startsWith('video/')) {
      const query = new URLSearchParams({ ...owner, ...(durationSeconds ? { durationSeconds: String(durationSeconds) } : {}) });
      return (await this.uploads.send<MediaSummary>('POST', `/v1/media${query.size ? `?${query}` : ''}`, file, { progress, signal })).code;
    }

    const video = await ok(
      mediaRegisterVideo({
        query: owner ?? {},
        body: { fileName: file.name, contentType: file.type, sizeBytes: file.size, durationSeconds },
        signal,
      }),
    );
    signal?.throwIfAborted(); // the generated client does not stop a request on a signal
    await sendToVimeo(file, video.uploadUrl, progress, signal);
    return video.code;
  }
}

/** How long a recording plays, in seconds, as the browser reads it from the file; nothing for other files and for those it cannot read. */
export function playTimeOf(file: File): Promise<number | undefined> {
  const tag = file.type.startsWith('audio/') ? 'audio' : file.type.startsWith('video/') ? 'video' : null;
  if (!tag) return Promise.resolve(undefined);
  return new Promise(resolve => {
    const player = document.createElement(tag);
    const url = URL.createObjectURL(file);
    const done = (seconds?: number) => {
      clearTimeout(timer);
      URL.revokeObjectURL(url);
      resolve(seconds && Number.isFinite(seconds) && seconds >= 1 ? Math.min(Math.round(seconds), 86_400) : undefined);
    };
    const timer = setTimeout(done, 5000);
    player.preload = 'metadata';
    player.onloadedmetadata = () => done(player.duration);
    player.onerror = () => done();
    player.src = url;
  });
}

/** A video given up stays in the registry as being uploaded until the service removes it. */
async function sendToVimeo(file: File, uploadUrl: string, progress: (percent: number) => void, signal?: AbortSignal): Promise<void> {
  const { Upload } = await import('tus-js-client');
  signal?.throwIfAborted();
  return new Promise((resolve, reject) => {
    const upload = new Upload(file, {
      uploadUrl,
      retryDelays: [0, 1000, 3000, 5000],
      storeFingerprintForResuming: false,
      onProgress: (sent, total) => progress(Math.round((100 * sent) / total)),
      onSuccess: () => resolve(),
      onError: () => reject(new Error('Wysyłanie filmu zostało przerwane. Dodaj plik ponownie.')),
    });
    signal?.addEventListener('abort', () => {
      void upload.abort();
      reject(signal.reason);
    });
    upload.start();
  });
}
