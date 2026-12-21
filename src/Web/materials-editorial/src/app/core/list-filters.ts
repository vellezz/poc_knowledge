import { Injectable, signal } from '@angular/core';
import type { KeptPage } from '../shared/pages';

/** A view of the list of materials or courses: everything, what waits for someone, or one state. */
export type SubjectView = 'all' | 'todo' | 'draft' | 'in_review' | 'approved' | 'published' | 'withdrawn' | 'bin';
export type SubjectSort = 'updated' | 'updated_asc' | 'title' | 'title_desc' | 'review';

/** The views with the names of their tabs and of their numbers in what the service counts. */
export const SUBJECT_VIEWS: { view: SubjectView; name: string; count: 'all' | 'todo' | 'draft' | 'inReview' | 'approved' | 'published' | 'withdrawn' }[] = [
  { view: 'all', name: 'Wszystkie', count: 'all' },
  { view: 'todo', name: 'Do zrobienia', count: 'todo' },
  { view: 'draft', name: 'Szkice', count: 'draft' },
  { view: 'in_review', name: 'Do sprawdzenia', count: 'inReview' },
  { view: 'approved', name: 'Sprawdzone', count: 'approved' },
  { view: 'published', name: 'Opublikowane', count: 'published' },
  { view: 'withdrawn', name: 'Wycofane', count: 'withdrawn' },
];

/** What the service is asked for to get a view. */
export const viewQuery = (view: SubjectView): { todo?: boolean; state?: string; deleted?: boolean } =>
  view === 'all' ? {} : view === 'todo' ? { todo: true } : view === 'bin' ? { deleted: true } : { state: view };

export type MediaView = 'all' | 'undescribed' | 'unused' | 'preparing' | 'expired' | 'bin';

/** Filters of the lists; they live as long as the panel, so coming back from an editor finds the list as it was. */
@Injectable({ providedIn: 'root' })
export class ListFilters {
  readonly materials = {
    query: signal(''),
    view: signal<SubjectView>('all'),
    type: signal(''),
    experience: signal(''),
    tag: signal(''),
    language: signal(''),
    /** `stale`: a translation to correct; `overdue`: past the review day. */
    attention: signal(''),
    /** `mine`: only what the editor has worked on. */
    whose: signal(''),
    sort: signal<SubjectSort>('updated'),
    size: signal('25'),
    page: signal<KeptPage | null>(null),
  };
  readonly courses = {
    query: signal(''),
    view: signal<SubjectView>('all'),
    experience: signal(''),
    language: signal(''),
    /** `mine`: only what the editor has worked on. */
    whose: signal(''),
    sort: signal<SubjectSort>('updated'),
    size: signal('25'),
    page: signal<KeptPage | null>(null),
  };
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
