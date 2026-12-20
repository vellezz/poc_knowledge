import { ApplicationRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { paged, type Page } from './paged';
import { type KeptPage, pages } from './pages';

/** A list of numbers given three at a time; the cursor is the number the next page begins with. */
function service(count: () => number) {
  const asked: (string | undefined)[] = [];
  let broken = false;
  const load = async (_: unknown, cursor: string | undefined): Promise<Page<number>> => {
    asked.push(cursor);
    if (broken) throw new Error('Brak połączenia.');
    const from = Number(cursor ?? 0);
    const items = Array.from({ length: Math.max(0, Math.min(3, count() - from)) }, (_, at) => from + at);
    return { items, nextCursor: from + 3 < count() ? String(from + 3) : null };
  };
  return { asked, load, breakIt: (now: boolean) => (broken = now) };
}

const settled = () => TestBed.inject(ApplicationRef).whenStable();

describe('a list with "show more"', () => {
  it('reads again every page that was on the screen, so the list stays where it was', async () => {
    let count = 8;
    const { load, asked } = service(() => count);
    const added = signal(0);
    const list = TestBed.runInInjectionContext(() => paged(() => 'all', load, added));
    await settled();
    await list.more();
    expect(list.items()).toEqual([0, 1, 2, 3, 4, 5]);

    count = 9;
    added.set(1);
    expect(list.items()).toEqual([0, 1, 2, 3, 4, 5]); // nothing blinks while the answer is on its way
    await settled();

    expect(list.items()).toEqual([0, 1, 2, 3, 4, 5]);
    expect(list.hasMore()).toBe(true);
    expect(asked).toEqual([undefined, '3', undefined, '3']);
    await list.more();
    expect(list.items()).toEqual([0, 1, 2, 3, 4, 5, 6, 7, 8]);
    expect(list.hasMore()).toBe(false);
  });

  it('starts from the first page when something else is asked for', async () => {
    const { load } = service(() => 8);
    const view = signal('all');
    const list = TestBed.runInInjectionContext(() => paged(view, load));
    await settled();
    await list.more();

    view.set('bin');
    await settled();

    expect(list.items()).toEqual([0, 1, 2]);
  });
});

describe('a list with pages', () => {
  it('comes back to the page it was left on, and to the first one when something else is asked for', async () => {
    const { load } = service(() => 8);
    const kept = signal<KeptPage | null>(null);
    const view = signal('all');
    const first = TestBed.runInInjectionContext(() => pages(view, load, kept));
    await settled();
    first.next();
    await settled();
    expect(first.items()).toEqual([3, 4, 5]);

    const again = TestBed.runInInjectionContext(() => pages(view, load, kept));
    await settled();
    expect(again.items()).toEqual([3, 4, 5]);
    expect(again.index()).toBe(1);
    again.previous();
    await settled();
    expect(again.items()).toEqual([0, 1, 2]);

    again.next();
    view.set('draft');
    await settled();
    expect(again.index()).toBe(0);
  });

  it('does not go further from a page that could not be read', async () => {
    const { load, breakIt } = service(() => 8);
    const list = TestBed.runInInjectionContext(() => pages(() => 'all', load));
    await settled();
    breakIt(true);
    list.next();
    await settled();

    expect(list.error()).toBe('Brak połączenia.');
    expect(list.hasNext()).toBe(false);
    list.next();
    expect(list.index()).toBe(1);

    breakIt(false);
    list.reload();
    await settled();
    expect(list.items()).toEqual([3, 4, 5]);
    expect(list.hasNext()).toBe(true);
  });
});
