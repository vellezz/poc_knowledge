import { ButtonDirective } from 'primeng/button';
import { Ask } from '../../../core/ask';
import { forEachMarked, purgedText } from '../../../shared/many';
import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { debounced } from '../../../shared/debounced';
import { form, FormField } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { ok } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { languageName } from '../../../shared/labels';
import { ListFilters, viewQuery } from '../../../core/list-filters';
import { pages } from '../../../shared/pages';
import { Permissions } from '../../../core/permissions';
import { type Marked, SubjectList } from '../../../shared/subject-list/subject-list';
import { Dialog } from '../../../shared/dialog/dialog';
import { Problem } from '../../../shared/problem/problem';
import { coursesCountsResource } from '../../../api/generated/@angular/common.gen';
import { coursesAddVersion, coursesCreate, coursesDelete, coursesList, coursesPurgeBin, coursesRestore, courseVersionsTransition } from '../../../api/generated';

@Component({
  selector: 'app-course-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, SubjectList, Problem, Dialog, FormField],
  templateUrl: './course-list.html',
})
export class CourseList {
  private readonly router = inject(Router);
  private readonly ask = inject(Ask);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly creator = viewChild.required<Dialog>('creator');

  protected readonly languages = computed(() =>
    this.dictionaries.languages().map(({ code, name }) => ({ code, name: languageName(code, name) })),
  );
  protected readonly experiences = computed(() => this.dictionaries.experiences());
  protected readonly writable = computed(() => this.permissions.can('write'));

  protected readonly filters = inject(ListFilters).courses;
  protected readonly fields = { query: form(this.filters.query), experience: form(this.filters.experience), language: form(this.filters.language), whose: form(this.filters.whose) };
  private readonly settled = debounced(this.filters.query, 300);
  /** What narrows the list whatever its view; the numbers of the views are counted with the same. */
  private readonly narrowing = computed(() => ({
    q: this.settled.value().trim() || undefined,
    experience: this.filters.experience() || undefined,
    language: this.filters.language() || undefined,
    mine: this.filters.whose() === 'mine' || undefined,
  }));
  protected readonly filtered = computed(() => Object.values(this.narrowing()).some(Boolean) || !!this.filters.query());
  private readonly counted = coursesCountsResource(() => ({ query: this.narrowing() }));
  protected readonly counts = computed(() => (this.counted.hasValue() ? this.counted.value() : undefined));
  protected readonly list = pages(
    () => ({ ...this.narrowing(), ...viewQuery(this.filters.view()), sort: this.filters.sort(), limit: Number(this.filters.size()) }),
    (query, cursor, signal) => ok(coursesList({ query: { ...query, cursor }, signal })),
    this.filters.page,
  );

  protected clear(): void {
    const { query, experience, language, whose } = this.filters;
    for (const filter of [query, experience, language, whose]) filter.set('');
  }

  protected readonly marked = signal<ReadonlySet<string>>(new Set());
  protected readonly working = signal(false);
  protected readonly outcome = signal('');

  protected async submitMany(marked: Marked[]): Promise<void> {
    const answer = await this.ask.ask({
      title: `Poprosić o sprawdzenie zaznaczonych ({marked.length})?`,
      text: 'Szkice trafią na listę „Do zrobienia” osób, które mogą je sprawdzić.',
      action: 'Poproś',
    });
    if (answer !== null) await this.many(marked, ({ draft }) => ok(courseVersionsTransition({ path: { id: draft! }, body: { action: 'submit' } })));
  }

  protected async removeMany(marked: Marked[]): Promise<void> {
    const answer = await this.ask.ask({
      title: `Usunąć zaznaczone kursy ({marked.length})?`,
      text: 'Trafią do kosza, z którego można je przywrócić. Czytelnicy przestaną je widzieć.',
      action: 'Usuń',
      danger: true,
    });
    if (answer !== null) await this.many(marked, ({ id }) => ok(coursesDelete({ path: { id } })));
  }

  protected async restoreMany(marked: Marked[]): Promise<void> {
    await this.many(marked, ({ id }) => ok(coursesRestore({ path: { id } })));
  }

  /** Removes for good what was named in the bin, or the whole bin. */
  protected async purge(marked: Marked[] | null): Promise<void> {
    await this.many([], async () => undefined, async () => purgedText(await ok(coursesPurgeBin({ body: { ids: marked?.map(({ id }) => id) } }))));
  }

  private async many(marked: Marked[], work: (one: Marked) => Promise<unknown>, whole?: () => Promise<string>): Promise<void> {
    this.working.set(true);
    this.outcome.set('');
    try {
      this.outcome.set(whole ? await whole() : await forEachMarked(marked, work));
    } catch (error) {
      this.beginError.set(error);
    } finally {
      this.working.set(false);
      this.marked.set(new Set());
      this.list.reload();
      this.counted.reload();
    }
  }

  protected readonly creating = signal(false);
  protected readonly createError = signal<unknown>(null);
  protected readonly beginError = signal<unknown>(null);

  protected async create(language: string): Promise<void> {
    this.creating.set(true);
    this.createError.set(null);
    try {
      const { id } = await ok(coursesCreate());
      const version = await this.firstVersion(id, language).catch(async error => {
        await coursesDelete({ path: { id } }); // a course without a single version would only be left on the list
        throw error;
      });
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

  /** Takes a deleted course out of the bin; what readers saw stays withdrawn until it is published again. */
  protected async restore(id: string): Promise<void> {
    this.beginError.set(null);
    try {
      await ok(coursesRestore({ path: { id } }));
      this.list.reload();
      this.counted.reload();
    } catch (error) {
      this.beginError.set(error);
    }
  }

  private async firstVersion(id: string, language: string): Promise<string> {
    return (await ok(coursesAddVersion({ path: { id }, body: { language } }))).id;
  }
}
