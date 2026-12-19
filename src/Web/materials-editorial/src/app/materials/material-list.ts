import { Component, computed, debounced, inject, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { CONTENT_TYPES, nameOf, newestOf, STATES, titleOf } from '../core/labels';
import { paged } from '../core/paged';
import { Dialog, Problem, StateBadge } from '../core/ui';

type Content = Schemas['ContentListItem'];

@Component({
  selector: 'app-material-list',
  imports: [RouterLink, StateBadge, Problem, Dialog],
  template: `
    <main class="screen">
      <div class="row between">
        <div>
          <h1>Materiały</h1>
          <p class="muted">Każdy język ma własną wersję i własny stan.</p>
        </div>
        <button type="button" class="primary" (click)="creator.open()">Nowy materiał</button>
      </div>
      <div class="row wrap filters">
        <label class="grow">Szukaj w tytułach<input #search type="search" [value]="query()" (input)="query.set(search.value)" /></label>
        <label>Typ
          <select #typeBox (change)="type.set(typeBox.value)">
            <option value="">Wszystkie typy</option>
            @for (option of types; track option[0]) {
              <option [value]="option[0]">{{ option[1] }}</option>
            }
          </select>
        </label>
        <label>Experience
          <select #experienceBox (change)="experience.set(experienceBox.value)">
            <option value="">Wszystkie</option>
            @for (option of experiences(); track option.code) {
              <option [value]="option.code">{{ option.name }}</option>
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
                @for (cell of row.languages; track cell.code) {
                  <td>
                    @if (cell.version; as version) {
                      <a class="plain" [routerLink]="['/materials', row.id, version.id]" [attr.aria-label]="row.title + ' · ' + cell.code">
                        <app-state [state]="version.state" [stale]="!!version.isStale" />
                      </a>
                    } @else {
                      <app-state />
                    }
                  </td>
                }
                <td>{{ row.review }}</td>
              </tr>
            } @empty {
              <tr><td class="muted" [attr.colspan]="4 + languages().length">{{ list.loading() ? 'Wczytywanie…' : 'Brak materiałów.' }}</td></tr>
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
  private readonly dictionaries = inject(Dictionaries);
  protected readonly creator = viewChild.required<Dialog>('creator');

  protected readonly types = Object.entries(CONTENT_TYPES);
  protected readonly states = Object.entries(STATES);
  protected readonly languages = computed(() => (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []));
  protected readonly experiences = computed(() => (this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : []));

  protected readonly query = signal('');
  private readonly settled = debounced(this.query, 300);
  protected readonly type = signal('');
  protected readonly experience = signal('');
  protected readonly state = signal('');

  protected readonly list = paged(
    () => ({
      q: this.settled.value() || undefined,
      type: this.type() || undefined,
      experience: this.experience() || undefined,
      state: this.state() || undefined,
    }),
    (filter, cursor, signal) => ok(this.api.get('/v1/materials/editorial/contents', { params: { query: { ...filter, cursor, limit: 25 } }, signal })),
  );

  protected readonly rows = computed(() => this.list.items().map(content => this.row(content)));

  protected readonly creating = signal(false);
  protected readonly createError = signal<unknown>(null);

  private row(content: Content) {
    const languages = this.languages().map(({ code }) => ({ code, version: newestOf(content.versions, code) }));
    const current = languages.flatMap(({ version }) => version ?? []);
    const names = new Map(this.experiences().map(experience => [experience.code, experience.name]));
    const reviews = current.map(version => String(version.reviewDueAt ?? '').slice(0, 10)).filter(Boolean).sort();
    return {
      id: content.id,
      title: titleOf(content.versions),
      type: nameOf(CONTENT_TYPES, content.type),
      experiences: [...new Set(current.flatMap(version => version.experiences))].map(code => names.get(code) ?? code).join(', '),
      languages,
      open: current[0]?.id,
      review: reviews[0] ?? '',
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
