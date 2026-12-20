import { Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Dictionaries } from './dictionaries';
import { Icon } from './icon';
import { dayOf, experiencesOf, IN_LANGUAGE, newestOf, shortDay, titleOf, type VersionLike } from './labels';
import type { paged } from './paged';
import { Permissions } from './permissions';
import { Problem } from './ui';
import { workOf } from './work';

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
  imports: [RouterLink, Problem, Icon],
  template: `
    <app-problem [error]="todo().error() ?? done().error()" />
    @for (group of groups(); track group.heading) {
      @if (group.rows.length) {
        <h2 class="group">{{ group.heading }}</h2>
        <ul class="items">
          <li class="cols small soft" aria-hidden="true"><span>Tytuł i stan</span><span class="about">{{ aboutLabel() }}</span><span class="who">Ostatnia zmiana</span><span></span></li>
          @for (row of group.rows; track row.id) {
            <li class="item">
              <div>
                @if (row.open; as version) {
                  <a class="name" [routerLink]="[home(), row.id, version]">{{ row.title }}</a>
                } @else {
                  <span class="name">{{ row.title }}</span>
                }
                <span [class]="'badge ' + row.tone">{{ row.label }}</span>
                <div class="small soft">{{ row.note }}</div>
              </div>
              <span class="small soft about">{{ row.about }}</span>
              <span class="small soft who" [title]="row.who ? 'Ostatni krok zrobił(a) ' + row.who + '. Ostatnia zmiana: ' + row.day : 'Ostatnia zmiana: ' + row.day">
                <time [attr.datetime]="row.changed">{{ row.when }}</time>{{ row.who ? ', ' + row.who : '' }}
              </span>
              @if (row.open; as version) {
                <a class="button go" tabindex="-1" aria-hidden="true" [routerLink]="[home(), row.id, version]">{{ row.action }}<app-icon name="forward" /></a>
              } @else if (writable()) {
                <button type="button" (click)="begin.emit(row.id)">Zacznij pisać</button>
              }
            </li>
          }
        </ul>
        @if (group.list.hasMore()) {
          <button type="button" [disabled]="group.list.loadingMore()" (click)="group.list.more()">Pokaż więcej</button>
        }
      }
    }
    @if (!todo().items().length && !done().items().length) {
      @if (todo().loading() || done().loading()) {
        <ul class="items waiting" role="status" aria-label="Wczytywanie">
          @for (row of [1, 2, 3, 4]; track row) {
            <li class="item"><div><i></i><i></i></div></li>
          }
        </ul>
      } @else if (filtered()) {
        <h2 class="group">Nic nie pasuje</h2>
        <button type="button" (click)="clear.emit()">Pokaż wszystkie</button>
      } @else if (!todo().error() && !done().error()) {
        <p>{{ empty() }}</p>
      }
    }
  `,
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
