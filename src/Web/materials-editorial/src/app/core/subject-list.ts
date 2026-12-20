import { Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Dictionaries } from './dictionaries';
import { experiencesOf, IN_LANGUAGE, newestOf, titleOf, type VersionLike } from './labels';
import type { paged } from './paged';
import { Permissions } from './permissions';
import { Problem } from './ui';
import { workOf } from './work';

export interface Subject {
  id: string;
  versions: (VersionLike & { experiences: string[]; isStale?: boolean; reviewDueAt?: unknown })[];
}

/** Materials or courses: first those waiting for someone, with the reason, then the rest. */
@Component({
  selector: 'app-subject-list',
  imports: [RouterLink, Problem],
  template: `
    <app-problem [error]="todo().error() ?? done().error()" />
    @for (group of groups(); track group.heading) {
      @if (group.rows.length) {
        <h2 class="group">{{ group.heading }}</h2>
        <ul class="items">
          @for (row of group.rows; track row.id) {
            <li class="item">
              <div>
                @if (row.open; as version) {
                  <a class="name" [routerLink]="[home(), row.id, version]">{{ row.title }}</a>
                } @else {
                  <span class="name">{{ row.title }}</span>
                }
                <div class="small" [class.soft]="!row.waits">{{ row.note }}</div>
              </div>
              @if (row.open; as version) {
                <a class="button" tabindex="-1" aria-hidden="true" [routerLink]="[home(), row.id, version]">{{ row.action }}</a>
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
        <p role="status">Wczytywanie…</p>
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
    return { id, title: titleOf(versions), open, waits: !!work, action: work?.action ?? 'Otwórz', note: work?.reason ?? this.about(subject) };
  }

  private about(subject: Subject): string {
    const { versions } = subject;
    if (!versions.length) return 'Nie ma jeszcze tekstu.';
    const experiences = this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : [];
    const published = versions.filter(({ state }) => state === 'published').map(({ language }) => IN_LANGUAGE[language] ?? language);
    const languages = [...new Set(published)].join(' i ');
    return [this.kindOf()(subject), experiencesOf(versions, experiences), languages || 'Wycofane'].filter(Boolean).join(', ');
  }
}
