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

/** What a purge of the bin did, as a sentence for the list. */
export function purgedText({ removed = 0, kept = 0, courses }: { removed?: number; kept?: number; courses: string[] }): string {
  const done = `Usunięto na stałe: ${removed}.`;
  if (!kept) return done;
  const named = courses.slice(0, 3).map(title => `„${title || 'Bez tytułu'}”`).join(', ');
  const more = courses.length > 3 ? ` i ${courses.length - 3} innych` : '';
  return `${done} Zostało: ${kept}, bo są lekcjami kursów z kosza (${named}${more}). Usuń na stałe te kursy albo opróżnij cały kosz.`;
}
