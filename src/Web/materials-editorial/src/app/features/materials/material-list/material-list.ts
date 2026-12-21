import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { debounced } from '../../../shared/debounced';
import { form, FormField } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { ok } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { CONTENT_TYPES, languageName, nameOf } from '../../../shared/labels';
import { ListFilters, viewQuery } from '../../../core/list-filters';
import { pages } from '../../../shared/pages';
import { Permissions } from '../../../core/permissions';
import { Ask } from '../../../core/ask';
import { forEachMarked, purgedText } from '../../../shared/many';
import { type Marked, type Subject, SubjectList } from '../../../shared/subject-list/subject-list';
import { Dialog } from '../../../shared/dialog/dialog';
import { Problem } from '../../../shared/problem/problem';
import { contentsCountsResource } from '../../../api/generated/@angular/common.gen';
import { contentsAddVersion, contentsCreate, contentsDelete, contentsList, contentsPurgeBin, coursesPurgeBin, contentsRestore, versionsTransition, type ContentListItem } from '../../../api/generated';

@Component({
  selector: 'app-material-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, SubjectList, Problem, Dialog, FormField],
  templateUrl: './material-list.html',
})
export class MaterialList {
  private readonly router = inject(Router);
  private readonly ask = inject(Ask);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly creator = viewChild.required<Dialog>('creator');

  protected readonly types = Object.entries(CONTENT_TYPES);
  protected readonly languages = computed(() =>
    this.dictionaries.languages().map(({ code, name }) => ({ code, name: languageName(code, name) })),
  );
  protected readonly experiences = computed(() => this.dictionaries.experiences());
  protected readonly tags = this.dictionaries.tags(() => 'pl').items;
  protected readonly writable = computed(() => this.permissions.can('write'));

  protected readonly filters = inject(ListFilters).materials;
  protected readonly fields = {
    query: form(this.filters.query),
    type: form(this.filters.type),
    experience: form(this.filters.experience),
    tag: form(this.filters.tag),
    language: form(this.filters.language),
    attention: form(this.filters.attention),
    whose: form(this.filters.whose),
  };
  private readonly settled = debounced(this.filters.query, 300);
  /** What narrows the list whatever its view; the numbers of the views are counted with the same. */
  private readonly narrowing = computed(() => ({
    q: this.settled.value().trim() || undefined,
    type: this.filters.type() || undefined,
    experience: this.filters.experience() || undefined,
    tag: this.filters.tag() || undefined,
    language: this.filters.language() || undefined,
    stale: this.filters.attention() === 'stale' || undefined,
    reviewOverdue: this.filters.attention() === 'overdue' || undefined,
    mine: this.filters.whose() === 'mine' || undefined,
  }));
  protected readonly filtered = computed(() => Object.values(this.narrowing()).some(Boolean) || !!this.filters.query());
  private readonly counted = contentsCountsResource(() => ({ query: this.narrowing() }));
  protected readonly counts = computed(() => (this.counted.hasValue() ? this.counted.value() : undefined));
  protected readonly list = pages(
    () => ({ ...this.narrowing(), ...viewQuery(this.filters.view()), sort: this.filters.sort(), limit: Number(this.filters.size()) }),
    (query, cursor, signal) => ok(contentsList({ query: { ...query, cursor }, signal })),
    this.filters.page,
  );
  protected kindOf = (subject: Subject) => nameOf(CONTENT_TYPES, (subject as ContentListItem).type);

  protected clear(): void {
    const { query, type, experience, tag, language, attention, whose } = this.filters;
    for (const filter of [query, type, experience, tag, language, attention, whose]) filter.set('');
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
    if (answer !== null) await this.many(marked, ({ draft }) => ok(versionsTransition({ path: { id: draft! }, body: { action: 'submit' } })));
  }

  protected async removeMany(marked: Marked[]): Promise<void> {
    const answer = await this.ask.ask({
      title: `Usunąć zaznaczone materiały ({marked.length})?`,
      text: 'Trafią do kosza, z którego można je przywrócić. Czytelnicy przestaną je widzieć.',
      action: 'Usuń',
      danger: true,
    });
    if (answer !== null) await this.many(marked, ({ id }) => ok(contentsDelete({ path: { id } })));
  }

  protected async restoreMany(marked: Marked[]): Promise<void> {
    await this.many(marked, ({ id }) => ok(contentsRestore({ path: { id } })));
  }

  /** Removes for good what was named in the bin, or the whole bin. */
  protected async purge(marked: Marked[] | null): Promise<void> {
    await this.many([], async () => undefined, async () => {
      // A course in the bin keeps its lessons there; the whole bin goes only when the courses go first.
      if (!marked) await ok(coursesPurgeBin({ body: {} }));
      return purgedText(await ok(contentsPurgeBin({ body: { ids: marked?.map(({ id }) => id) } })));
    });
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

  protected async create(type: string, language: string): Promise<void> {
    this.creating.set(true);
    this.createError.set(null);
    try {
      const { id } = await ok(contentsCreate({ body: { type } }));
      const version = await this.firstVersion(id, language).catch(async error => {
        await contentsDelete({ path: { id } }); // a material without a single version would only be left on the list
        throw error;
      });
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

  /** Takes a deleted material out of the bin; what readers saw stays withdrawn until it is published again. */
  protected async restore(id: string): Promise<void> {
    this.beginError.set(null);
    try {
      await ok(contentsRestore({ path: { id } }));
      this.list.reload();
      this.counted.reload();
    } catch (error) {
      this.beginError.set(error);
    }
  }

  private async firstVersion(id: string, language: string): Promise<string> {
    return (await ok(contentsAddVersion({ path: { id }, body: { language } }))).id;
  }
}
