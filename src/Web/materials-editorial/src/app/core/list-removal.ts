import { computed, inject, signal } from '@angular/core';
import { Permissions } from './permissions';
import { Ask } from './ui';

/** Deleting a whole material or course from its list. Use in an injection context. */
export function listRemoval() {
  const ask = inject(Ask);
  const permissions = inject(Permissions);
  const busy = signal(false);
  const error = signal<unknown>(null);
  return {
    allowed: computed(() => permissions.can('delete')),
    busy: busy.asReadonly(),
    error: error.asReadonly(),
    async remove(question: { title: string; text: string }, call: () => Promise<unknown>, done: () => void): Promise<void> {
      if ((await ask.ask({ ...question, action: 'Usuń', danger: true })) === null) return;
      busy.set(true);
      error.set(null);
      try {
        await call();
        done();
      } catch (problem) {
        error.set(problem);
      } finally {
        busy.set(false);
      }
    },
  };
}
