import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Dictionaries } from '../../core/dictionaries';
import { Icon } from '../icon/icon';
import { dayOf, experiencesOf, IN_LANGUAGE, newestOf, shortDay, titleOf, type VersionLike } from '../labels';
import type { paged } from '../paged';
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

/** Materials or courses: first those waiting for someone, with the reason, then the rest. */
@Component({
  selector: 'app-subject-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, Problem, Icon],
  templateUrl: './subject-list.html',
  styleUrl: './subject-list.scss',
})
export class SubjectList {
  readonly home = input.required<string>();
  readonly todo = input.required<ReturnType<typeof paged<Subject, unknown>>>();
  readonly done = input.required<ReturnType<typeof paged<Subject, unknown>>>();
  /** Whether a search or a filter narrows the list. */
  readonly filtered = input(false);
  readonly empty = input.required<string>();
  /** The name of the column that says what a subject is and for whom. */
  readonly aboutLabel = input('Rodzaj i aplikacja');
  /** The kind of a subject, put before the other things said about it. */
  readonly kindOf = input<(subject: Subject) => string>(() => '');
  readonly clear = output<void>();
  /** A subject left without any version. */
  readonly begin = output<string>();

  private readonly dictionaries = inject(Dictionaries);
  private readonly permissions = inject(Permissions);
  protected readonly writable = computed(() => this.permissions.can('write'));

  protected readonly groups = computed(() => [
    { heading: 'Do zrobienia', list: this.todo(), rows: this.todo().items().map(subject => this.row(subject)) },
    { heading: 'Opublikowane', list: this.done(), rows: this.done().items().map(subject => this.row(subject)) },
  ]);

  private row(subject: Subject) {
    const { id, versions } = subject;
    const work = workOf(versions);
    const open = work?.version ?? (newestOf(versions, 'pl') ?? versions[0])?.id;
    const published = [...new Set(versions.filter(({ state }) => state === 'published').map(({ language }) => IN_LANGUAGE[language] ?? language))].join(' i ');
    const experiences = this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : [];
    const rest = !versions.length ? { label: 'Pusty', tone: 'draft', note: 'Nie ma jeszcze tekstu.' } : published ? { label: 'Opublikowane', tone: 'published', note: `Czytelnicy widzą wersję ${published}.` } : { label: 'Wycofane', tone: 'withdrawn', note: 'Czytelnicy tego nie widzą.' };
    return {
      id,
      title: titleOf(versions),
      open,
      action: work?.action ?? 'Otwórz',
      label: work?.label ?? rest.label,
      tone: work?.tone ?? rest.tone,
      note: work?.reason ?? rest.note,
      about: [this.kindOf()(subject), experiencesOf(versions, experiences)].filter(Boolean).join(', '),
      who: subject.lastActor ?? '',
      changed: subject.updatedAt,
      when: shortDay(subject.updatedAt),
      day: dayOf(subject.updatedAt),
    };
  }
}
