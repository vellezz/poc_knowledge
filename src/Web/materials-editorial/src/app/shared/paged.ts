import { computed, linkedSignal, resource, signal } from '@angular/core';
import { messageFrom } from '../core/api-error';

export interface Page<T> {
  items: T[];
  nextCursor?: string | null;
}

/**
 * A list read page by page, each one added under the last; a change of the parameters starts it again. Reading it again
 * (`reload`, or a change of what `again` gives) reads every page that was on the screen, so the list stays where it was.
 * Use in an injection context.
 */
export function paged<T, P>(
  params: () => P,
  load: (params: P, cursor: string | undefined, signal?: AbortSignal) => Promise<Page<T>>,
  again: () => unknown = () => undefined,
) {
  /** How many pages are on the screen. */
  const depth = linkedSignal<P, number>({ source: params, computation: () => 1 });
  const read = resource({
    params: () => ({ value: params(), again: again() }),
    loader: async ({ params: { value }, abortSignal }): Promise<Page<T>> => {
      const items: T[] = [];
      let cursor: string | null | undefined;
      for (let page = 0, pages = depth(); page < pages; page++) {
        const next = await load(value, cursor ?? undefined, abortSignal);
        items.push(...next.items);
        cursor = next.nextCursor;
        if (!cursor) break;
      }
      return { items, nextCursor: cursor };
    },
  });
  // What was read before stays on the screen until the next answer comes, so the list does not blink.
  const shown = linkedSignal<Page<T> | undefined, Page<T> | undefined>({
    source: () => (read.hasValue() ? read.value() : undefined),
    computation: (now, before) => now ?? before?.value,
  });
  const loadingMore = signal(false);
  const moreError = linkedSignal<P, string | null>({ source: params, computation: () => null });

  return {
    items: computed(() => shown()?.items ?? []),
    loading: read.isLoading,
    error: computed(() => (read.error() ? messageFrom(read.error()) : moreError())),
    hasMore: computed(() => !!shown()?.nextCursor),
    loadingMore: loadingMore.asReadonly(),
    reload: () => read.reload(),
    async more(): Promise<void> {
      const started = shown();
      if (!started?.nextCursor || loadingMore()) return;
      loadingMore.set(true);
      moreError.set(null);
      try {
        const next = await load(params(), started.nextCursor);
        // A change of the parameters or another reading in the meantime began another list.
        if (shown() !== started) return;
        depth.update(pages => pages + 1);
        shown.set({ items: [...started.items, ...next.items], nextCursor: next.nextCursor });
      } catch (error) {
        moreError.set(messageFrom(error));
      } finally {
        loadingMore.set(false);
      }
    },
  };
}
