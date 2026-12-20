import { inject, Injectable } from '@angular/core';
import { Api, ok } from '../../core/api';
import { ApiError } from '../../core/api-error';
import { Ask } from '../../core/ask';

/** As many codes as the service takes in one question. */
const CODES_AT_ONCE = 100;

/** Which files are used, and the removal of those that are not. */
@Injectable({ providedIn: 'root' })
export class MediaRemoval {
  private readonly api = inject(Api);
  private readonly ask = inject(Ask);

  async used(codes: readonly string[], signal?: AbortSignal): Promise<Set<string>> {
    const parts = Array.from({ length: Math.ceil(codes.length / CODES_AT_ONCE) }, (_, at) => codes.slice(at * CODES_AT_ONCE, (at + 1) * CODES_AT_ONCE));
    const answers = await Promise.all(
      parts.map(part => ok(this.api.get('/v1/materials/editorial/where-used/media', { params: { query: { codes: part } }, signal }))),
    );
    return new Set(answers.flatMap(({ items }) => items));
  }

  /** Asks and removes the files nothing uses; the removed ones, or null when the user gave up. */
  async remove(files: readonly { code: string; name: string }[]): Promise<string[] | null> {
    const used = await this.used(files.map(({ code }) => code));
    const free = files.filter(({ code }) => !used.has(code));
    const kept = files.length - free.length;
    if (!free.length) throw new Error('Te pliki są w użyciu, więc nie można ich usunąć.');
    const answer = await this.ask.ask({
      title: free.length === 1 ? `Usunąć „${free[0].name}”?` : `Usunąć pliki: ${free.length}?`,
      text: `Nie da się tego cofnąć.${kept ? ` Pominiemy pliki, które są w użyciu: ${kept}.` : ''}`,
      action: 'Usuń',
      danger: true,
    });
    if (answer === null) return null;
    const removed: string[] = [];
    for (const { code } of free) {
      try {
        await ok(this.api.delete('/v1/media/{code}', { params: { path: { code } } }));
        removed.push(code);
      } catch (error) {
        // Used or removed by someone in the meantime; the others still go.
        if (!(error instanceof ApiError && [404, 409].includes(error.status))) throw error;
      }
    }
    return removed;
  }
}
