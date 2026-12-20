import { computed, linkedSignal, resource, signal } from '@angular/core';
import { messageFrom } from '../core/api-error';

export interface Page<T> {
  items: T[];
  nextCursor?: string | null;
}

/** A list read page by page; a change of the parameters starts it again. Use in an injection context. */
export function paged<T, P>(params: () => P, load: (params: P, cursor: string | undefined, signal?: AbortSignal) => Promise<Page<T>>) {
  const first = resource({
    params: () => ({ value: params() }),
    loader: ({ params: { value }, abortSignal }) => load(value, undefined, abortSignal),
  });
  const page = computed(() => (first.hasValue() ? first.value() : undefined));
  const rest = linkedSignal<Page<T>>(() => ({ items: [], nextCursor: page()?.nextCursor }));
  const loadingMore = signal(false);
  const moreError = signal<string | null>(null);

  return {
    items: computed(() => [...(page()?.items ?? []), ...rest().items]),
    loading: first.isLoading,
    error: computed(() => (first.error() ? messageFrom(first.error()) : moreError())),
    hasMore: computed(() => !!rest().nextCursor),
    loadingMore: loadingMore.asReadonly(),
    reload: () => first.reload(),
    async more(): Promise<void> {
      const started = rest();
      if (!started.nextCursor || loadingMore()) return;
      loadingMore.set(true);
      moreError.set(null);
      try {
        const next = await load(params(), started.nextCursor);
        // A change of the parameters in the meantime began another list.
        if (rest() === started) rest.set({ items: [...started.items, ...next.items], nextCursor: next.nextCursor });
      } catch (error) {
        moreError.set(messageFrom(error));
      } finally {
        loadingMore.set(false);
      }
    },
  };
}
