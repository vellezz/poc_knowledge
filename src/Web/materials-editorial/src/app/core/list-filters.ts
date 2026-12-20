import { Service, signal } from '@angular/core';

export type MediaView = 'all' | 'undescribed' | 'unused' | 'preparing' | 'expired' | 'bin';

/** Filters of the lists; they live as long as the panel, so coming back from an editor finds the list as it was. */
@Service()
export class ListFilters {
  readonly materials = { query: signal(''), filter: signal('') };
  readonly courses = { query: signal(''), filter: signal('') };
  readonly media = {
    query: signal(''),
    kind: signal(''),
    label: signal(''),
    view: signal<MediaView>('all'),
    sort: signal('newest'),
    /** The material whose files are shown. */
    material: signal<{ id: string; title: string } | null>(null),
    tiles: signal(true),
  };
}
