import { effect, signal, untracked, type Signal } from '@angular/core';

/**
 * What a source says once it has not changed for a while. Angular 22 has it built in; the panel stays on 21,
 * the version of the main application, so it keeps its own, with the same shape.
 */
export function debounced<T>(source: () => T, wait: number): { readonly value: Signal<T> } {
  const value = signal(untracked(source));
  effect(onCleanup => {
    const next = source();
    const timer = setTimeout(() => value.set(next), wait);
    onCleanup(() => clearTimeout(timer));
  });
  return { value: value.asReadonly() };
}
