import { inject, Injectable } from '@angular/core';
import { Api, ok } from '../../core/api';
import { typed } from './file-types';
import { mediaRegisterVideo, type MediaSummary } from '../../api/generated';

/** The material or course a file is uploaded for; it decides the folder of the file. */
export type Owner = { contentId: string } | { courseId: string } | null;

@Injectable({ providedIn: 'root' })
export class MediaUpload {
  private readonly api = inject(Api);

  /** Puts a file into the registry and returns its code. A video goes from the browser straight to Vimeo. */
  async upload(given: File, owner: Owner, progress: (percent: number | null) => void, signal?: AbortSignal): Promise<string> {
    const file = typed(given);
    progress(null);
    if (!file.type.startsWith('video/')) {
      const folder = owner ? `?${new URLSearchParams(owner)}` : '';
      return (await this.api.upload<MediaSummary>('POST', `/v1/media${folder}`, file, { progress, signal })).code;
    }

    const video = await ok(
      mediaRegisterVideo({
        query: owner ?? {},
        body: { fileName: file.name, contentType: file.type, sizeBytes: file.size },
        signal,
      }),
    );
    await sendToVimeo(file, video.uploadUrl, progress, signal);
    return video.code;
  }
}

/** A video given up stays in the registry as being uploaded until the service removes it. */
async function sendToVimeo(file: File, uploadUrl: string, progress: (percent: number) => void, signal?: AbortSignal): Promise<void> {
  const { Upload } = await import('tus-js-client');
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
