import { Injectable, signal } from '@angular/core';

export type MediaView = 'all' | 'undescribed' | 'unused' | 'preparing';

/** Filters of the lists; they live as long as the panel, so coming back from an editor finds the list as it was. */
@Injectable({ providedIn: 'root' })
export class ListFilters {
  readonly materials = { query: signal(''), filter: signal('') };
  readonly courses = { query: signal(''), filter: signal('') };
  readonly media = {
    query: signal(''),
    kind: signal(''),
    view: signal<MediaView>('all'),
    sort: signal('newest'),
    /** The material whose files are shown. */
    material: signal<{ id: string; title: string } | null>(null),
    tiles: signal(true),
  };
}
