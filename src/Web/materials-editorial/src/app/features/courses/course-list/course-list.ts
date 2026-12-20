import { ChangeDetectionStrategy, Component, computed, debounced, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ok } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { languageName } from '../../../shared/labels';
import { ListFilters } from '../../../core/list-filters';
import { paged } from '../../../shared/paged';
import { Permissions } from '../../../core/permissions';
import { SubjectList } from '../../../shared/subject-list/subject-list';
import { Dialog } from '../../../shared/dialog/dialog';
import { Problem } from '../../../shared/problem/problem';

@Component({
  selector: 'app-course-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SubjectList, Problem, Dialog],
  templateUrl: './course-list.html',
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
