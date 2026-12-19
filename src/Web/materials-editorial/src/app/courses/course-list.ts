import { Component, computed, debounced, inject, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api, ok } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { experiencesOf, newestOf, reviewOf, STATES, titleOf } from '../core/labels';
import { LanguageCell } from '../core/language-cell';
import { ListFilters } from '../core/list-filters';
import { listRemoval } from '../core/list-removal';
import { paged } from '../core/paged';
import { Permissions } from '../core/permissions';
import { Dialog, Problem } from '../core/ui';

@Component({
  selector: 'app-course-list',
  imports: [RouterLink, LanguageCell, Problem, Dialog],
  template: `
    <main class="screen">
      <div class="row between">
        <div>
          <h1>Kursy</h1>
          <p class="muted">Kurs układa materiały w moduły; każdy język publikuje się osobno.</p>
        </div>
        @if (writable()) {
          <button type="button" class="primary" (click)="creator.open()">Nowy kurs</button>
        }
      </div>
      <div class="row wrap filters">
        <label class="grow">Szukaj w tytułach<input #search type="search" [value]="query()" (input)="query.set(search.value)" /></label>
        <label>Język
          <select #languageBox (change)="language.set(languageBox.value)">
            <option value="">Wszystkie</option>
            @for (option of languages(); track option.code) {
              <option [value]="option.code" [selected]="option.code === language()">{{ option.name }}</option>
            }
          </select>
        </label>
      </div>
      <div class="row wrap" role="group" aria-label="Stan">
        <button type="button" class="chip" [attr.aria-pressed]="state() === ''" (click)="state.set('')">Wszystkie</button>
        @for (option of states; track option[0]) {
          <button type="button" class="chip" [attr.aria-pressed]="state() === option[0]" (click)="state.set(option[0])">{{ option[1].label }}</button>
        }
      </div>
      <app-problem [error]="removeError()" />
      <app-problem [error]="list.error()" />
      <div class="card table">
        <table>
          <thead>
            <tr>
              <th>Tytuł</th>
              <th>Experience</th>
              @for (language of languages(); track language.code) {
                <th>{{ language.name }}</th>
              }
              <th>Przegląd</th>
              <th></th>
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
                <td>{{ row.experiences }}</td>
                @for (language of languages(); track language.code) {
                  <td><app-language-cell home="/courses" [owner]="row.id" [title]="row.title" [language]="language.code" [versions]="row.versions" /></td>
                }
                <td [class.overdue]="row.overdue">{{ row.review }}</td>
                <td class="end">
                  @if (removable()) {
                    <button type="button" class="danger" [attr.aria-label]="'Usuń: ' + row.title" [disabled]="removing()" (click)="remove(row)">Usuń</button>
                  }
                </td>
              </tr>
            } @empty {
              <tr><td class="muted" [attr.colspan]="4 + languages().length">{{ list.loading() ? 'Wczytywanie…' : 'Brak kursów.' }}</td></tr>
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
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly creator = viewChild.required<Dialog>('creator');

  protected readonly states = Object.entries(STATES);
  protected readonly languages = computed(() => (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []));
  private readonly filters = inject(ListFilters).courses;
  protected readonly query = this.filters.query;
  private readonly settled = debounced(this.query, 300);
  protected readonly state = this.filters.state;
  protected readonly language = this.filters.language;

  protected readonly list = paged(
    () => ({ q: this.settled.value() || undefined, language: this.language() || undefined, state: this.state() || undefined }),
    (filter, cursor, signal) => ok(this.api.get('/v1/materials/editorial/courses', { params: { query: { ...filter, cursor, limit: 25 } }, signal })),
  );

  protected readonly rows = computed(() => {
    const experiences = this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : [];
    return this.list.items().map(({ id, versions }) => ({
      id,
      title: titleOf(versions),
      experiences: experiencesOf(versions, experiences),
      versions,
      open: this.languages().flatMap(({ code }) => newestOf(versions, code) ?? [])[0]?.id,
      ...reviewOf(versions),
    }));
  });

  private readonly removal = listRemoval();
  protected readonly removable = this.removal.allowed;
  protected readonly removing = this.removal.busy;
  protected readonly removeError = this.removal.error;
  protected readonly writable = computed(() => this.permissions.can('write'));

  protected remove(row: { id: string; title: string }): Promise<void> {
    return this.removal.remove(
      { title: `Usunąć kurs „${row.title}”?`, text: 'Kurs zniknie razem ze wszystkimi wersjami językowymi. Materiały z lekcji zostaną.' },
      () => ok(this.api.delete('/v1/materials/editorial/courses/{id}', { params: { path: { id: row.id } } })),
      () => this.list.reload(),
    );
  }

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
