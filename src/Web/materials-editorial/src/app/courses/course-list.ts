import { Component, computed, debounced, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ok } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { languageName } from '../core/labels';
import { ListFilters } from '../core/list-filters';
import { paged } from '../core/paged';
import { Permissions } from '../core/permissions';
import { SubjectList } from '../core/subject-list';
import { Dialog, Problem } from '../core/ui';

@Component({
  selector: 'app-course-list',
  imports: [SubjectList, Problem, Dialog],
  template: `
    <main class="screen">
      <div class="head">
        <h1>Kursy</h1>
        <input #search type="search" aria-label="Szukaj" placeholder="Szukaj w tytułach" [value]="query()" (input)="query.set(search.value)" />
        <select #box aria-label="Pokaż" (change)="experience.set(box.value)">
          <option value="">Wszystkie</option>
          @for (option of experiences(); track option.code) {
            <option [value]="option.code" [selected]="option.code === experience()">{{ option.name }}</option>
          }
        </select>
        @if (writable()) {
          <button type="button" class="primary" (click)="creator.open()">Nowy kurs</button>
        }
      </div>
      <app-problem [error]="beginError()" />
      <app-subject-list home="/courses" aboutLabel="Aplikacja" [todo]="todo" [done]="done" [filtered]="!!(query() || experience())" empty="Nie ma jeszcze żadnego kursu." (clear)="query.set(''); experience.set('')" (begin)="begin($event)" />
    </main>
    <app-dialog #creator title="Nowy kurs">
      <form (submit)="$event.preventDefault(); create(newLanguage.value)">
        <label>Język, od którego zaczynasz
          <select #newLanguage>
            @for (language of languages(); track language.code) {
              <option [value]="language.code" [selected]="language.code === 'pl'">{{ language.name }}</option>
            }
          </select>
        </label>
        <app-problem [error]="createError()" />
        <div class="row end">
          <button type="button" (click)="creator.close()">Anuluj</button>
          <button type="submit" class="primary" [disabled]="creating() || !languages().length">Utwórz</button>
        </div>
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

  protected readonly languages = computed(() =>
    (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []).map(({ code, name }) => ({ code, name: languageName(code, name) })),
  );
  protected readonly experiences = computed(() => (this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : []));
  protected readonly writable = computed(() => this.permissions.can('write'));

  private readonly filters = inject(ListFilters).courses;
  protected readonly query = this.filters.query;
  protected readonly experience = this.filters.filter;
  private readonly settled = debounced(this.query, 300);
  protected readonly todo = this.listOf(true);
  protected readonly done = this.listOf(false);

  private listOf(todo: boolean) {
    return paged(
      () => ({ todo, q: this.settled.value().trim() || undefined, experience: this.experience() || undefined }),
      (filter, cursor, signal) => ok(this.api.get('/v1/materials/editorial/courses', { params: { query: { ...filter, cursor, limit: 25 } }, signal })),
    );
  }

  protected readonly creating = signal(false);
  protected readonly createError = signal<unknown>(null);
  protected readonly beginError = signal<unknown>(null);

  protected async create(language: string): Promise<void> {
    this.creating.set(true);
    this.createError.set(null);
    try {
      const { id } = await ok(this.api.post('/v1/materials/editorial/courses'));
      const version = await this.firstVersion(id, language);
      this.creator().close();
      await this.router.navigate(['/courses', id, version]);
    } catch (error) {
      this.createError.set(error);
    } finally {
      this.creating.set(false);
    }
  }

  protected async begin(id: string): Promise<void> {
    this.beginError.set(null);
    try {
      await this.router.navigate(['/courses', id, await this.firstVersion(id, 'pl')]);
    } catch (error) {
      this.beginError.set(error);
    }
  }

  private async firstVersion(id: string, language: string): Promise<string> {
    return (await ok(this.api.post('/v1/materials/editorial/courses/{id}/versions', { params: { path: { id } }, body: { language } }))).id;
  }
}
