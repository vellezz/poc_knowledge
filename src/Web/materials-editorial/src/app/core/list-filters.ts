import { Injectable, signal } from '@angular/core';

/** Filters of the lists; they live as long as the panel, so coming back from an editor finds the list as it was. */
@Injectable({ providedIn: 'root' })
export class ListFilters {
  readonly materials = {
    query: signal(''),
    type: signal(''),
    experience: signal(''),
    language: signal(''),
    state: signal(''),
    waiting: signal<'' | 'stale' | 'overdue'>(''),
  };
  readonly courses = { query: signal(''), language: signal(''), state: signal('') };
  readonly media = { query: signal(''), kind: signal('') };
}
