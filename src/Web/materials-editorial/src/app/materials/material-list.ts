import { Component, computed, debounced, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { CONTENT_TYPES, languageName, nameOf } from '../core/labels';
import { ListFilters } from '../core/list-filters';
import { paged } from '../core/paged';
import { Permissions } from '../core/permissions';
import { type Subject, SubjectList } from '../core/subject-list';
import { Dialog, Problem } from '../core/ui';

/** What the list can be narrowed to: the name of the filter and its value. */
const filterOf = (choice: string): Record<string, string | boolean> => {
  const [name, value] = choice.split('=');
  return name ? { [name]: value === 'true' || value } : {};
};

@Component({
  selector: 'app-material-list',
  imports: [SubjectList, Problem, Dialog],
  template: `
    <main class="screen">
      <div class="head">
        <h1>Materiały</h1>
        <input #search type="search" aria-label="Szukaj" placeholder="Szukaj w tytułach i treści" [value]="query()" (input)="query.set(search.value)" />
        <select #box aria-label="Pokaż" (change)="filter.set(box.value)">
          <option value="">Wszystkie</option>
          <optgroup label="Rodzaj">
            @for (option of types; track option[0]) {
              <option [value]="'type=' + option[0]" [selected]="filter() === 'type=' + option[0]">{{ option[1] }}</option>
            }
          </optgroup>
          <optgroup label="Aplikacja">
            @for (option of experiences(); track option.code) {
              <option [value]="'experience=' + option.code" [selected]="filter() === 'experience=' + option.code">{{ option.name }}</option>
            }
          </optgroup>
          <optgroup label="Co się dzieje">
            @for (option of happening; track option[0]) {
              <option [value]="option[0]" [selected]="filter() === option[0]">{{ option[1] }}</option>
            }
          </optgroup>
        </select>
        @if (writable()) {
          <button type="button" class="primary" (click)="creator.open()">Nowy materiał</button>
        }
      </div>
      <app-problem [error]="beginError()" />
      <app-subject-list home="/materials" [todo]="todo" [done]="done" [filtered]="!!(query() || filter())" [kindOf]="kindOf" empty="Nie ma jeszcze żadnego materiału." (clear)="query.set(''); filter.set('')" (begin)="begin($event)" />
    </main>
    <app-dialog #creator title="Nowy materiał">
      <form (submit)="$event.preventDefault(); create(newType.value, newLanguage.value)">
        <label>Rodzaj
          <select #newType>
            @for (option of types; track option[0]) {
              <option [value]="option[0]">{{ option[1] }}</option>
            }
          </select>
        </label>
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
export class MaterialList {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly creator = viewChild.required<Dialog>('creator');

  protected readonly types = Object.entries(CONTENT_TYPES);
  protected readonly happening = [
    ['state=in_review', 'Czeka na sprawdzenie'],
    ['stale=true', 'Tłumaczenie do poprawienia'],
    ['reviewOverdue=true', 'Po terminie przeglądu'],
    ['state=withdrawn', 'Wycofane'],
  ];
  protected readonly languages = computed(() =>
    (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []).map(({ code, name }) => ({ code, name: languageName(code, name) })),
  );
  protected readonly experiences = computed(() => (this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : []));
  protected readonly writable = computed(() => this.permissions.can('write'));

  private readonly filters = inject(ListFilters).materials;
  protected readonly query = this.filters.query;
  protected readonly filter = this.filters.filter;
  private readonly settled = debounced(this.query, 300);
  protected readonly todo = this.listOf(true);
  protected readonly done = this.listOf(false);
  protected kindOf = (subject: Subject) => nameOf(CONTENT_TYPES, (subject as Schemas['ContentListItem']).type);

  private listOf(todo: boolean) {
    return paged(
      () => ({ todo, q: this.settled.value().trim() || undefined, ...filterOf(this.filter()) }),
      (filter, cursor, signal) => ok(this.api.get('/v1/materials/editorial/contents', { params: { query: { ...filter, cursor, limit: 25 } }, signal })),
    );
  }

  protected readonly creating = signal(false);
  protected readonly createError = signal<unknown>(null);
  protected readonly beginError = signal<unknown>(null);

  protected async create(type: string, language: string): Promise<void> {
    this.creating.set(true);
    this.createError.set(null);
    try {
      const { id } = await ok(this.api.post('/v1/materials/editorial/contents', { body: { type } }));
      const version = await this.firstVersion(id, language);
      this.creator().close();
      await this.router.navigate(['/materials', id, version]);
    } catch (error) {
      this.createError.set(error);
    } finally {
      this.creating.set(false);
    }
  }

  protected async begin(id: string): Promise<void> {
    this.beginError.set(null);
    try {
      await this.router.navigate(['/materials', id, await this.firstVersion(id, 'pl')]);
    } catch (error) {
      this.beginError.set(error);
    }
  }

  private async firstVersion(id: string, language: string): Promise<string> {
    return (await ok(this.api.post('/v1/materials/editorial/contents/{id}/versions', { params: { path: { id } }, body: { language } }))).id;
  }
}
