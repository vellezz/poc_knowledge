import { computed, linkedSignal, resource } from '@angular/core';
import { messageFrom } from '../core/api-error';
import type { Page } from './paged';

/**
 * A list read one page at a time, forwards and back. The service only knows what comes after a row, so the way back
 * goes over the pages already seen. A change of the parameters starts from the first page. Use in an injection context.
 */
export function pages<T, P>(params: () => P, load: (params: P, cursor: string | undefined, signal: AbortSignal) => Promise<Page<T>>) {
  /** Where each page seen so far begins; the last one is the page on the screen. */
  const trail = linkedSignal<P, (string | undefined)[]>({ source: params, computation: () => [undefined] });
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
    hasNext: computed(() => !read.isLoading() && !!page()?.nextCursor),
    reload: () => read.reload(),
    next(): void {
      const cursor = page()?.nextCursor;
      if (cursor && !read.isLoading()) trail.update(seen => [...seen, cursor]);
    },
    previous(): void {
      trail.update(seen => (seen.length > 1 ? seen.slice(0, -1) : seen));
    },
  };
}

export type Pages<T> = ReturnType<typeof pages<T, unknown>>;
