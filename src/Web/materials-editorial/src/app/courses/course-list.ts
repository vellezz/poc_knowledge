import { Component, computed, debounced, inject, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api, ok } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { newestOf, STATES, titleOf } from '../core/labels';
import { paged } from '../core/paged';
import { Dialog, Problem, StateBadge } from '../core/ui';

@Component({
  selector: 'app-course-list',
  imports: [RouterLink, StateBadge, Problem, Dialog],
  template: `
    <main class="screen">
      <div class="row between">
        <div>
          <h1>Kursy</h1>
          <p class="muted">Kurs układa materiały w moduły; każdy język publikuje się osobno.</p>
        </div>
        <button type="button" class="primary" (click)="creator.open()">Nowy kurs</button>
      </div>
      <label>Szukaj w tytułach<input #search type="search" [value]="query()" (input)="query.set(search.value)" /></label>
      <div class="row wrap" role="group" aria-label="Stan">
        <button type="button" class="chip" [attr.aria-pressed]="state() === ''" (click)="state.set('')">Wszystkie</button>
        @for (option of states; track option[0]) {
          <button type="button" class="chip" [attr.aria-pressed]="state() === option[0]" (click)="state.set(option[0])">{{ option[1].label }}</button>
        }
      </div>
      <app-problem [error]="list.error()" />
      <div class="card table">
        <table>
          <thead>
            <tr>
              <th>Tytuł</th>
              @for (language of languages(); track language.code) {
                <th>{{ language.name }}</th>
              }
            </tr>
          </thead>
          <tbody>
            @for (row of rows(); track row.id) {
              <tr>
                <td>
                  @if (row.open) {
                    <a [routerLink]="['/courses', row.id, row.open]">{{ row.title }}</a>
                  } @else {
                    {{ row.title }}
                  }
                </td>
                @for (cell of row.languages; track cell.code) {
                  <td>
                    @if (cell.version; as version) {
                      <a class="plain" [routerLink]="['/courses', row.id, version.id]" [attr.aria-label]="row.title + ' · ' + cell.code"><app-state [state]="version.state" /></a>
                    } @else {
                      <app-state />
                    }
                  </td>
                }
              </tr>
            } @empty {
              <tr><td class="muted" [attr.colspan]="1 + languages().length">{{ list.loading() ? 'Wczytywanie…' : 'Brak kursów.' }}</td></tr>
            }
          </tbody>
        </table>
      </div>
      @if (list.hasMore()) {
        <button type="button" [disabled]="list.loadingMore()" (click)="list.more()">Pokaż więcej</button>
      }
    </main>
    <app-dialog #creator title="Nowy kurs">
      <form (submit)="$event.preventDefault(); create(newLanguage.value)">
        <label>Język pierwszej wersji
          <select #newLanguage>
            @for (language of languages(); track language.code) {
              <option [value]="language.code">{{ language.name }}</option>
            }
          </select>
        </label>
        <app-problem [error]="createError()" />
        <div class="row end"><button type="submit" class="primary" [disabled]="creating() || !languages().length">Utwórz</button></div>
      </form>
    </app-dialog>
  `,
})
export class CourseList {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly creator = viewChild.required<Dialog>('creator');

  protected readonly states = Object.entries(STATES);
  protected readonly languages = computed(() => (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []));
  protected readonly query = signal('');
  private readonly settled = debounced(this.query, 300);
  protected readonly state = signal('');

  protected readonly list = paged(
    () => ({ q: this.settled.value() || undefined, state: this.state() || undefined }),
    (filter, cursor, signal) => ok(this.api.get('/v1/materials/editorial/courses', { params: { query: { ...filter, cursor, limit: 25 } }, signal })),
  );

  protected readonly rows = computed(() =>
    this.list.items().map(course => {
      const languages = this.languages().map(({ code }) => ({ code, version: newestOf(course.versions, code) }));
      return { id: course.id, title: titleOf(course.versions), languages, open: languages.find(({ version }) => version)?.version?.id };
    }),
  );

  protected readonly creating = signal(false);
  protected readonly createError = signal<unknown>(null);

  protected async create(language: string): Promise<void> {
    this.creating.set(true);
    this.createError.set(null);
    try {
      const { id } = await ok(this.api.post('/v1/materials/editorial/courses'));
      const version = await ok(this.api.post('/v1/materials/editorial/courses/{id}/versions', { params: { path: { id } }, body: { language } }));
      this.creator().close();
      await this.router.navigate(['/courses', id, version.id]);
    } catch (error) {
      this.createError.set(error);
    } finally {
      this.creating.set(false);
    }
  }
}
