import { inject, Injectable } from '@angular/core';
import { ok } from '../../core/api';
import { ApiError } from '../../core/api-error';
import { Ask } from '../../core/ask';
import { inParts } from './media-labels';
import { mediaDelete, mediaPurge, mediaRestore, whereUsedFindUsedMedia } from '../../api/generated';

/** Which files are used, and the way of those that are not into the bin and out of it. */
@Injectable({ providedIn: 'root' })
export class MediaRemoval {
  private readonly ask = inject(Ask);

  async used(codes: readonly string[], signal?: AbortSignal): Promise<Set<string>> {
    const answers = await Promise.all(
      inParts(codes).map(part => ok(whereUsedFindUsedMedia({ query: { codes: part }, signal }))),
    );
    return new Set(answers.flatMap(({ items }) => items));
  }

  /** Puts the files nothing uses into the bin; says which went there and how many were left because something uses them. */
  async bin(codes: readonly string[]): Promise<{ binned: string[]; kept: number }> {
    const used = await this.used(codes);
    const free = codes.filter(code => !used.has(code));
    const binned: string[] = [];
    for (const code of free) {
      try {
        await ok(mediaDelete({ path: { code } }));
        binned.push(code);
      } catch (error) {
        // Used or removed by someone in the meantime; the others still go.
        if (!(error instanceof ApiError && [404, 409].includes(error.status))) throw error;
      }
    }
    return { binned, kept: codes.length - binned.length };
  }

  /** Out of the bin, back among the files. */
  async restore(codes: readonly string[]): Promise<void> {
    for (const code of codes) await ok(mediaRestore({ path: { code } }));
  }

  /** Asks and removes files of the bin for good; false when the user gave up. */
  async purge(codes: readonly string[]): Promise<boolean> {
    const answer = await this.ask.ask({
      title: codes.length === 1 ? 'Usunąć plik na zawsze?' : `Usunąć na zawsze pliki: ${codes.length}?`,
      text: 'Znikną razem z wcześniejszymi wersjami. Tego nie da się cofnąć.',
      action: 'Usuń na zawsze',
      danger: true,
    });
    if (answer === null) return false;
    for (const code of codes) await ok(mediaPurge({ path: { code } }));
    return true;
  }
}
