import { computed, linkedSignal, resource, untracked, type WritableSignal } from '@angular/core';
import { messageFrom } from '../core/api-error';
import type { Page } from './paged';

/** Where each page seen so far begins; the last one is the page on the screen. */
type Trail = (string | undefined)[];
/** The way to a page of one list, kept so that coming back to the list finds the same page. */
export interface KeptPage {
  of: string;
  trail: Trail;
}

/**
 * A list read one page at a time, forwards and back. The service only knows what comes after a row, so the way back
 * goes over the pages already seen. A change of the parameters starts from the first page. Use in an injection context.
 */
export function pages<T, P>(params: () => P, load: (params: P, cursor: string | undefined, signal: AbortSignal) => Promise<Page<T>>, kept?: WritableSignal<KeptPage | null>) {
  const trail = linkedSignal<P, Trail>({
    source: params,
    computation: value => {
      const was = untracked(() => kept?.());
      return was && was.of === JSON.stringify(value) ? was.trail : [undefined];
    },
  });
  const go = (seen: Trail) => {
    trail.set(seen);
    kept?.set({ of: JSON.stringify(untracked(params)), trail: seen });
  };
  const read = resource({
    params: () => ({ value: params(), cursor: trail().at(-1) }),
    loader: ({ params: { value, cursor }, abortSignal }) => load(value, cursor, abortSignal),
  });
  // The page before stays on the screen until the next one comes, so the list does not blink.
  const page = linkedSignal<Page<T> | undefined, Page<T> | undefined>({
    source: () => (read.hasValue() ? read.value() : undefined),
    computation: (now, before) => now ?? before?.value,
  });

  return {
    items: computed(() => page()?.items ?? []),
    loading: read.isLoading,
    error: computed(() => (read.error() ? messageFrom(read.error()) : null)),
    /** The number of the page on the screen, from zero. */
    index: computed(() => trail().length - 1),
    hasPrevious: computed(() => trail().length > 1),
    // After a page that could not be read the screen still shows the one before; its end is not where the next page begins.
    hasNext: computed(() => !read.isLoading() && !read.error() && !!page()?.nextCursor),
    reload: () => read.reload(),
    next(): void {
      const cursor = page()?.nextCursor;
      if (cursor && !read.isLoading() && !read.error()) go([...trail(), cursor]);
    },
    previous(): void {
      if (trail().length > 1) go(trail().slice(0, -1));
    },
  };
}

export type Pages<T> = ReturnType<typeof pages<T, unknown>>;
