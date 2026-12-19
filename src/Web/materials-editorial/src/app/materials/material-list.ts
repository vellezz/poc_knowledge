import { Component, computed, debounced, inject, resource, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { CONTENT_TYPES, experiencesOf, nameOf, newestOf, reviewOf, STATES, titleOf } from '../core/labels';
import { LanguageCell } from '../core/language-cell';
import { ListFilters } from '../core/list-filters';
import { listRemoval } from '../core/list-removal';
import { paged } from '../core/paged';
import { Permissions } from '../core/permissions';
import { Dialog, Problem } from '../core/ui';

type Content = Schemas['ContentListItem'];

@Component({
  selector: 'app-material-list',
  imports: [RouterLink, LanguageCell, Problem, Dialog],
  template: `
    <main class="screen">
      <div class="row between">
        <div>
          <h1>Materiały</h1>
          <p class="muted">Każdy język ma własną wersję i własny stan.</p>
        </div>
        @if (writable()) {
          <button type="button" class="primary" (click)="creator.open()">Nowy materiał</button>
        }
      </div>
      <div class="row wrap filters">
        <label class="grow">Szukaj w tytułach<input #search type="search" [value]="query()" (input)="query.set(search.value)" /></label>
        <label>Typ
          <select #typeBox (change)="type.set(typeBox.value)">
            <option value="">Wszystkie typy</option>
            @for (option of types; track option[0]) {
              <option [value]="option[0]" [selected]="option[0] === type()">{{ option[1] }}</option>
            }
          </select>
        </label>
        <label>Experience
          <select #experienceBox (change)="experience.set(experienceBox.value)">
            <option value="">Wszystkie</option>
            @for (option of experiences(); track option.code) {
              <option [value]="option.code" [selected]="option.code === experience()">{{ option.name }}</option>
            }
          </select>
        </label>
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
        <button type="button" class="chip" [attr.aria-pressed]="!state() && !waiting()" (click)="show('', '')">Wszystkie</button>
        @for (option of states; track option[0]) {
          <button type="button" class="chip" [attr.aria-pressed]="state() === option[0]" (click)="show(option[0], '')">{{ option[1].label }}{{ option[0] === 'in_review' ? counted('inReview') : '' }}</button>
        }
        <button type="button" class="chip" [attr.aria-pressed]="waiting() === 'stale'" (click)="show('', 'stale')">Nieaktualne tłumaczenia{{ counted('staleTranslations') }}</button>
        <button type="button" class="chip" [attr.aria-pressed]="waiting() === 'overdue'" (click)="show('', 'overdue')">Po terminie przeglądu{{ counted('reviewOverdue') }}</button>
      </div>
      <app-problem [error]="removeError()" />
      <app-problem [error]="list.error()" />
      <div class="card table">
        <table>
          <thead>
            <tr>
              <th>Tytuł</th>
              <th>Typ</th>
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
                    <a [routerLink]="['/materials', row.id, row.open]">{{ row.title }}</a>
                  } @else {
                    {{ row.title }}
                  }
                </td>
                <td>{{ row.type }}</td>
                <td>{{ row.experiences }}</td>
                @for (language of languages(); track language.code) {
                  <td><app-language-cell home="/materials" [owner]="row.id" [title]="row.title" [language]="language.code" [versions]="row.versions" /></td>
                }
                <td [class.overdue]="row.overdue">{{ row.review }}</td>
                <td class="end">
                  @if (removable()) {
                    <button type="button" class="danger" [attr.aria-label]="'Usuń: ' + row.title" [disabled]="removing()" (click)="remove(row)">Usuń</button>
                  }
                </td>
              </tr>
            } @empty {
              <tr><td class="muted" [attr.colspan]="5 + languages().length">{{ list.loading() ? 'Wczytywanie…' : 'Brak materiałów.' }}</td></tr>
            }
          </tbody>
        </table>
      </div>
      @if (list.hasMore()) {
        <button type="button" [disabled]="list.loadingMore()" (click)="list.more()">Pokaż więcej</button>
      }
    </main>
    <app-dialog #creator title="Nowy materiał">
      <form (submit)="$event.preventDefault(); create(newType.value, newLanguage.value)">
        <label>Typ
          <select #newType>
            @for (option of types; track option[0]) {
              <option [value]="option[0]">{{ option[1] }}</option>
            }
          </select>
        </label>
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
export class MaterialList {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly creator = viewChild.required<Dialog>('creator');

  protected readonly types = Object.entries(CONTENT_TYPES);
  protected readonly states = Object.entries(STATES);
  protected readonly languages = computed(() => (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []));
  protected readonly experiences = computed(() => (this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : []));

  private readonly filters = inject(ListFilters).materials;
  protected readonly query = this.filters.query;
  private readonly settled = debounced(this.query, 300);
  protected readonly type = this.filters.type;
  protected readonly experience = this.filters.experience;
  protected readonly language = this.filters.language;
  protected readonly state = this.filters.state;
  /** Published versions past their review date, or translations that fell behind. */
  protected readonly waiting = this.filters.waiting;

  protected readonly list = paged(
    () => ({
      q: this.settled.value() || undefined,
      type: this.type() || undefined,
      experience: this.experience() || undefined,
      language: this.language() || undefined,
      state: this.state() || undefined,
      stale: this.waiting() === 'stale' || undefined,
      reviewOverdue: this.waiting() === 'overdue' || undefined,
    }),
    (filter, cursor, signal) => ok(this.api.get('/v1/materials/editorial/contents', { params: { query: { ...filter, cursor, limit: 25 } }, signal })),
  );

  private readonly counts = resource({ loader: () => ok(this.api.get('/v1/materials/editorial/contents/counts')) });
  protected counted = (name: keyof Schemas['ContentCounts']) => (this.counts.hasValue() ? ` (${this.counts.value()[name]})` : '');

  protected show(state: string, waiting: '' | 'stale' | 'overdue'): void {
    this.state.set(state);
    this.waiting.set(waiting);
  }

  private readonly removal = listRemoval();
  protected readonly removable = this.removal.allowed;
  protected readonly removing = this.removal.busy;
  protected readonly removeError = this.removal.error;
  protected readonly writable = computed(() => this.permissions.can('write'));

  protected remove(row: { id: string; title: string }): Promise<void> {
    return this.removal.remove(
      { title: `Usunąć materiał „${row.title}”?`, text: 'Materiał zniknie razem ze wszystkimi wersjami językowymi, także opublikowanymi.' },
      () => ok(this.api.delete('/v1/materials/editorial/contents/{id}', { params: { path: { id: row.id } } })),
      () => {
        this.list.reload();
        this.counts.reload();
      },
    );
  }

  protected readonly rows = computed(() => this.list.items().map(content => this.row(content)));

  protected readonly creating = signal(false);
  protected readonly createError = signal<unknown>(null);

  private row(content: Content) {
    return {
      id: content.id,
      title: titleOf(content.versions),
      type: nameOf(CONTENT_TYPES, content.type),
      experiences: experiencesOf(content.versions, this.experiences()),
      versions: content.versions,
      open: this.languages().flatMap(({ code }) => newestOf(content.versions, code) ?? [])[0]?.id,
      ...reviewOf(content.versions),
    };
  }

  protected async create(type: string, language: string): Promise<void> {
    this.creating.set(true);
    this.createError.set(null);
    try {
      const { id } = await ok(this.api.post('/v1/materials/editorial/contents', { body: { type } }));
      const version = await ok(this.api.post('/v1/materials/editorial/contents/{id}/versions', { params: { path: { id } }, body: { language } }));
      this.creator().close();
      await this.router.navigate(['/materials', id, version.id]);
    } catch (error) {
      this.createError.set(error);
    } finally {
      this.creating.set(false);
    }
  }
}
