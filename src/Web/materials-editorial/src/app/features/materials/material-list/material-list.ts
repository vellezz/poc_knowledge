import { ChangeDetectionStrategy, Component, computed, debounced, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ok, type Schemas } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { CONTENT_TYPES, languageName, nameOf } from '../../../shared/labels';
import { ListFilters } from '../../../core/list-filters';
import { paged } from '../../../shared/paged';
import { Permissions } from '../../../core/permissions';
import { type Subject, SubjectList } from '../../../shared/subject-list/subject-list';
import { Dialog } from '../../../shared/dialog/dialog';
import { Problem } from '../../../shared/problem/problem';

/** What the list can be narrowed to: the name of the filter and its value. */
const filterOf = (choice: string): Record<string, string | boolean> => {
  const [name, value] = choice.split('=');
  return name ? { [name]: value === 'true' || value } : {};
};

@Component({
  selector: 'app-material-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SubjectList, Problem, Dialog],
  templateUrl: './material-list.html',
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
