import { inject, Injectable } from '@angular/core';
import { Upload } from 'tus-js-client';
import { Api, ok, type Schemas } from '../core/api';

/** The material or course a file is uploaded for; it decides the folder of the file. */
export type Owner = { contentId: string } | { courseId: string } | null;

export const ACCEPTED: Record<string, string> = {
  image: 'image/jpeg,image/png,image/webp,image/gif,image/svg+xml',
  audio: 'audio/mpeg,audio/mp4,audio/aac,audio/ogg,audio/wav',
  video: 'video/mp4,video/quicktime,video/webm',
  attachment: '.pdf,.docx,.xlsx,.pptx',
};

@Injectable({ providedIn: 'root' })
export class MediaUpload {
  private readonly api = inject(Api);

  /** Puts a file into the registry and returns its code. A video goes from the browser straight to Vimeo. */
  async upload(file: File, owner: Owner, progress: (percent: number | null) => void): Promise<string> {
    progress(null);
    if (!file.type.startsWith('video/')) {
      const folder = owner ? `?${new URLSearchParams(owner)}` : '';
      return (await this.api.upload<Schemas['MediaSummary']>('POST', `/v1/media${folder}`, file)).code;
    }

    const video = await ok(
      this.api.post('/v1/media/videos', {
        params: { query: owner ?? {} },
        body: { fileName: file.name, contentType: file.type, sizeBytes: file.size },
      }),
    );
    await sendToVimeo(file, video.uploadUrl, progress);
    return video.code;
  }
}

function sendToVimeo(file: File, uploadUrl: string, progress: (percent: number) => void): Promise<void> {
  return new Promise((resolve, reject) =>
    new Upload(file, {
      uploadUrl,
      retryDelays: [0, 1000, 3000, 5000],
      storeFingerprintForResuming: false,
      onProgress: (sent, total) => progress(Math.round((100 * sent) / total)),
      onSuccess: () => resolve(),
      onError: () => reject(new Error('Wysyłanie filmu do Vimeo zostało przerwane. Wgraj plik ponownie.')),
    }).start(),
  );
}
