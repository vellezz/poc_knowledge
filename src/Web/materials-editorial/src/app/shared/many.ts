import { messageFrom } from '../core/api-error';

/** Does the same to each of the marked subjects, one after another, and says how it went. */
export async function forEachMarked<T extends { title: string }>(marked: readonly T[], work: (one: T) => Promise<unknown>): Promise<string> {
  const failed: string[] = [];
  for (const one of marked) {
    try {
      await work(one);
    } catch (error) {
      failed.push(`${one.title || 'Bez tytułu'}: ${messageFrom(error)}`);
    }
  }
  const done = `Zrobione: ${marked.length - failed.length}.`;
  return failed.length ? `${done} Nie udało się: ${failed.length} (${failed.join('; ')}).` : done;
}
