import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, inject, input, model, output, signal } from '@angular/core';
import { form, FormField } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { Dictionaries } from '../../core/dictionaries';
import type { SubjectSort, SubjectView } from '../../core/list-filters';
import { SUBJECT_VIEWS } from '../../core/list-filters';
import { Button } from 'primeng/button';
import { Tooltip } from 'primeng/tooltip';
import { Icon } from '../icon/icon';
import { dayOf, experiencesOf, IN_LANGUAGE, newestOf, shortDay, titleOf, today, type VersionLike } from '../labels';
import type { Pages } from '../pages';
import { Permissions } from '../../core/permissions';
import { Problem } from '../problem/problem';
import { workOf } from '../work';

export interface Subject {
  id: string;
  updatedAt: string;
  /** The login of the one who took the newest step of any version. */
  lastActor?: string | null;
  versions: (VersionLike & { experiences: string[]; isStale?: boolean; reviewDueAt?: unknown })[];
}

/** How many subjects each view has; the names are those of the service. */
export type SubjectCounts = Partial<Record<(typeof SUBJECT_VIEWS)[number]['count'] | 'deleted', number>>;

const SIZES = ['25', '50'];
const NONE: ReadonlySet<string> = new Set();

/** A subject marked on the list, with its draft when it has one. */
export interface Marked {
  id: string;
  title: string;
  draft?: string;
}

/** Materials or courses as one table: the views are tabs, the headings sort, the pages go forwards and back. */
@Component({
  selector: 'app-subject-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, RouterLink, Problem, Icon, FormField, Button, Tooltip],
  templateUrl: './subject-list.html',
  styleUrl: './subject-list.scss',
})
export class SubjectList {
  readonly home = input.required<string>();
  readonly list = input.required<Pages<Subject>>();
  readonly counts = input<SubjectCounts>();
  readonly view = model.required<SubjectView>();
  readonly sort = model.required<SubjectSort>();
  /** How many rows a page has. */
  readonly size = model.required<string>();
  /** Whether a search or a filter narrows the list. */
  readonly filtered = input(false);
  readonly empty = input.required<string>();
  /** The name of the column that says what a subject is and for whom. */
  readonly aboutLabel = input('Rodzaj i aplikacja');
  /** The kind of a subject, put before the other things said about it. */
  readonly kindOf = input<(subject: Subject) => string>(() => '');
  /** A subject left without any version. */
  readonly begin = output<string>();
  /** Whether the deleted subjects can be looked at and restored. */
  readonly bin = input(false);
  /** A deleted subject to take out of the bin. */
  readonly restore = output<string>();
  /** What the table is called for someone who cannot see it. */
  readonly label = input('Lista');
  /** Whether several subjects can be marked and worked on at once. */
  readonly selectable = input(false);
  readonly marked = model<ReadonlySet<string>>(NONE);
  /** Whether the work on the marked subjects is going on. */
  readonly working = input(false);
  /** How the work on the marked subjects ended. */
  readonly outcome = input('');
  readonly submitMany = output<Marked[]>();
  readonly removeMany = output<Marked[]>();
  /** Marked subjects of the bin to take out of it. */
  readonly restoreMany = output<Marked[]>();
  /** What else goes when the whole bin is emptied, said before it is confirmed. */
  readonly emptyingNote = input('');
  /** Subjects of the bin to remove for good; none named means the whole bin. */
  readonly purge = output<Marked[] | null>();
  /** What is about to be removed for good, until it is confirmed or given up. */
  protected readonly purging = signal<Marked[] | 'all' | null>(null);
  protected readonly sure = computed(() => {
    const doomed = this.purging();
    if (doomed === 'all') return `Usunąć na stałe wszystko z kosza (${this.counts()?.deleted ?? this.rows().length})?`;
    return doomed?.length === 1 ? `Usunąć na stałe „${doomed[0].title || 'Bez tytułu'}”?` : `Usunąć na stałe zaznaczone (${doomed?.length ?? 0})?`;
  });

  private readonly dictionaries = inject(Dictionaries);
  private readonly permissions = inject(Permissions);
  protected readonly writable = computed(() => this.permissions.can('write'));
  protected readonly restorable = computed(() => this.permissions.can('delete'));
  protected readonly sizes = SIZES;
  protected readonly sizeField = form(this.size);

  protected readonly tabs = computed((): { view: SubjectView; name: string; count?: number }[] => [
    ...SUBJECT_VIEWS.map(({ view, name, count }) => ({ view, name, count: this.counts()?.[count] })),
    ...(this.bin() ? [{ view: 'bin' as const, name: 'Kosz', count: this.counts()?.deleted }] : []),
  ]);
  private readonly total = computed(() => this.tabs().find(({ view }) => view === this.view())?.count);
  /** Which rows are on the screen, as "26–50 z 340". */
  protected readonly range = computed(() => {
    const shown = this.list().items().length;
    if (!shown) return '';
    const from = this.list().index() * Number(this.size()) + 1;
    const total = this.total();
    return `${from}–${from + shown - 1}${total === undefined ? '' : ` z ${total}`}`;
  });
  protected readonly rows = computed(() => this.list().items().map(subject => this.row(subject)));
  protected readonly none = NONE;
  protected readonly picking = computed(() => (this.view() === 'bin' ? this.restorable() : this.selectable() && (this.writable() || this.restorable())));
  /** The marked subjects that are on the page; what was marked on another page does not count. */
  protected readonly chosen = computed((): Marked[] =>
    this.picking() ? this.rows().filter(({ id }) => this.marked().has(id)).map(({ id, title, draft }) => ({ id, title, draft })) : [],
  );
  protected readonly drafts = computed(() => this.chosen().filter(({ draft }) => draft));
  protected readonly allMarked = computed(() => this.rows().length > 0 && this.chosen().length === this.rows().length);

  protected mark(id: string): void {
    const marked = new Set(this.marked());
    if (!marked.delete(id)) marked.add(id);
    this.marked.set(marked);
  }

  protected markAll(all: boolean): void {
    this.marked.set(all ? new Set(this.rows().map(({ id }) => id)) : NONE);
  }

  /** The heading of a column sorts by it; pressed again it turns the order round. */
  protected sortBy(first: SubjectSort, other: SubjectSort): void {
    this.sort.set(this.sort() === first ? other : first);
  }

  protected arrow(up: SubjectSort, down: SubjectSort): 'ascending' | 'descending' | null {
    return this.sort() === up ? 'ascending' : this.sort() === down ? 'descending' : null;
  }

  private row(subject: Subject) {
    const { id, versions } = subject;
    const work = workOf(versions);
    const open = work?.version ?? (newestOf(versions, 'pl') ?? versions[0])?.id;
    const published = [...new Set(versions.filter(({ state }) => state === 'published').map(({ language }) => IN_LANGUAGE[language] ?? language))].join(' i ');
    const experiences = this.dictionaries.experiences();
    const rest = !versions.length ? { label: 'Pusty', tone: 'draft', note: 'Nie ma jeszcze tekstu.' } : published ? { label: 'Opublikowane', tone: 'published', note: `Czytelnicy widzą wersję ${published}.` } : { label: 'Wycofane', tone: 'withdrawn', note: 'Czytelnicy tego nie widzą.' };
    // The nearest day on which a published version has to be looked through.
    const review = versions.filter(({ state, reviewDueAt }) => state === 'published' && reviewDueAt).map(({ reviewDueAt }) => String(reviewDueAt).slice(0, 10)).sort()[0];
    return {
      id,
      title: titleOf(versions),
      open,
      draft: versions.find(({ state }) => state === 'draft')?.id,
      action: work?.action ?? 'Otwórz',
      label: work?.label ?? rest.label,
      tone: work?.tone ?? rest.tone,
      note: work?.reason ?? rest.note,
      about: [this.kindOf()(subject), experiencesOf(versions, experiences)].filter(Boolean).join(', '),
      review: review ? shortDay(review) : '',
      reviewLate: !!review && review <= today(),
      who: subject.lastActor ?? '',
      changed: subject.updatedAt,
      when: shortDay(subject.updatedAt),
      day: dayOf(subject.updatedAt),
    };
  }
}
