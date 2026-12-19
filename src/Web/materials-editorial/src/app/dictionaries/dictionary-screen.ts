import { Component, computed, inject, input, linkedSignal, resource, signal, viewChild } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Api, ok } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { Permissions } from '../core/permissions';
import { Ask, Problem } from '../core/ui';
import { Usages, usagesOf } from '../core/usages';
import { MediaPicker } from '../media/media-picker';
import { MediaThumb } from '../media/media-thumb';

type Kind = 'tags' | 'terms' | 'persons';

interface Texts {
  name: string;
  definition: string;
  title: string;
  bio: string;
  photoMediaCode: string;
}

type Entry = { code: string; language: string } & Partial<Texts>;

const KINDS: Record<Kind, { label: string; one: string }> = {
  tags: { label: 'Tagi', one: 'tag' },
  terms: { label: 'Pojęcia', one: 'pojęcie' },
  persons: { label: 'Osoby', one: 'osobę' },
};

const textsOf = (entry: Entry | undefined): Texts => ({
  name: entry?.name ?? '',
  definition: entry?.definition ?? '',
  title: entry?.title ?? '',
  bio: entry?.bio ?? '',
  photoMediaCode: entry?.photoMediaCode ?? '',
});

const sameTexts = (one: Texts, other: Texts) => JSON.stringify(one) === JSON.stringify(other);

/** Tags, terms and persons: one code with texts in every language. */
@Component({
  selector: 'app-dictionary-screen',
  imports: [RouterLink, RouterLinkActive, Problem, Usages, MediaPicker, MediaThumb],
  host: { '(window:beforeunload)': 'warn($event)' },
  template: `
    <main class="screen">
      <div class="row between">
        <div>
          <h1>Słowniki</h1>
          <p class="muted">Pozycje, które redakcja wybiera w materiałach i kursach. Kod jest wspólny, teksty są osobne dla każdego języka.</p>
        </div>
        @if (writable()) {
          <button type="button" class="primary" (click)="select('')">Dodaj {{ kinds[kind()].one }}</button>
        }
      </div>
      <nav class="row" aria-label="Słownik">
        @for (option of kindList; track option[0]) {
          <a class="button" [routerLink]="['/dictionaries', option[0]]" routerLinkActive="chosen" ariaCurrentWhenActive="page">{{ option[1].label }}</a>
        }
      </nav>
      <label>Szukaj<input #search type="search" [value]="query()" (input)="query.set(search.value)" /></label>
      <app-problem [error]="entries.error()" />
      <div class="media">
        <div class="media-main card table">
          <table>
            <thead>
              <tr>
                <th>Kod</th>
                @for (option of languages(); track option.code) {
                  <th>{{ option.name }}</th>
                }
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.code) {
                <tr>
                  <td><button type="button" class="link" [attr.aria-pressed]="selected() === row.code" (click)="select(row.code)">{{ row.code }}</button></td>
                  @for (name of row.names; track $index) {
                    <td>{{ name || '—' }}</td>
                  }
                </tr>
              } @empty {
                <tr><td [attr.colspan]="1 + languages().length" class="muted">{{ entries.isLoading() ? 'Wczytywanie…' : 'Brak pozycji.' }}</td></tr>
              }
            </tbody>
          </table>
        </div>
        @if (selected() !== null) {
          <aside class="card">
            <h2>{{ selected() || 'Nowa pozycja' }}</h2>
            <div class="row" role="group" aria-label="Język tekstów">
              @for (option of languages(); track option.code) {
                <button type="button" class="chip" [attr.aria-pressed]="language() === option.code" (click)="show(option.code)">{{ option.name }}</button>
              }
            </div>
            <form (submit)="$event.preventDefault(); save()">
              <fieldset class="plain" [disabled]="!writable()">
                @if (!selected()) {
                  <label>Kod<input #codeBox required pattern="[a-z0-9\\-]+" maxlength="64" [value]="code()" (input)="code.set(codeBox.value)" />
                    <small>Małe litery bez polskich znaków, cyfry i myślniki. Kodu nie da się później zmienić.</small>
                  </label>
                }
                <label>{{ kind() === 'persons' ? 'Imię i nazwisko' : 'Nazwa' }}<input #name required [value]="texts().name" (input)="edit({ name: name.value })" /></label>
                @if (kind() === 'terms') {
                  <label>Definicja<textarea #definition required rows="5" [value]="texts().definition" (input)="edit({ definition: definition.value })"></textarea></label>
                }
                @if (kind() === 'persons') {
                  <label>Tytuł lub funkcja<input #title [value]="texts().title" (input)="edit({ title: title.value })" /></label>
                  <label>Biogram<textarea #bio rows="4" [value]="texts().bio" (input)="edit({ bio: bio.value })"></textarea></label>
                  <div class="field">
                    <span class="label">Zdjęcie</span>
                    @if (texts().photoMediaCode; as photo) {
                      <app-media-thumb [code]="photo" kind="image" />
                    }
                    <div class="row">
                      <button type="button" (click)="pickPhoto()">{{ texts().photoMediaCode ? 'Zmień zdjęcie' : 'Wybierz zdjęcie' }}</button>
                      @if (texts().photoMediaCode) {
                        <button type="button" (click)="edit({ photoMediaCode: '' })">Usuń zdjęcie</button>
                      }
                    </div>
                  </div>
                }
                <div class="row end">
                  <button type="submit" class="primary" [disabled]="busy() || !unsaved()">Zapisz</button>
                </div>
              </fieldset>
            </form>
            @if (kind() === 'terms' && selected()) {
              <app-usages [uses]="uses()" [loading]="usage.isLoading()" empty="Pojęcia nie używa żadna wersja." />
              <app-problem [error]="usage.error()" />
            }
            <app-problem [error]="error()" />
            @if (own() && writable()) {
              <button type="button" class="danger" [disabled]="busy()" (click)="remove()">Usuń w tym języku</button>
            }
          </aside>
        }
      </div>
    </main>
    <app-media-picker [language]="language()" />
  `,
})
export class DictionaryScreen {
  readonly kind = input.required<Kind>();

  private readonly api = inject(Api);
  private readonly ask = inject(Ask);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);
  private readonly picker = viewChild.required(MediaPicker);

  protected readonly kinds = KINDS;
  protected readonly kindList = Object.entries(KINDS);
  protected readonly writable = computed(() => this.permissions.can('dictionaries'));
  protected readonly languages = computed(() => (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []));

  protected readonly entries = resource({
    params: () => ({ kind: this.kind(), languages: this.languages().map(({ code }) => code) }),
    loader: async ({ params: { kind, languages } }): Promise<Entry[]> =>
      (await Promise.all(languages.map((language): Promise<Entry[]> => this.dictionaries[kind](language)))).flat(),
  });
  private readonly all = computed(() => (this.entries.hasValue() ? this.entries.value() : []));

  protected readonly query = linkedSignal<Kind, string>({ source: this.kind, computation: () => '' });
  protected readonly rows = computed(() => {
    const query = this.query().trim().toLowerCase();
    const codes = [...new Set(this.all().map(({ code }) => code))].sort();
    return codes
      .map(code => ({ code, names: this.languages().map(language => this.find(code, language.code)?.name ?? '') }))
      .filter(({ code, names }) => [code, ...names].some(text => text.toLowerCase().includes(query)));
  });

  /** The code being edited, empty for a new one, null for none. */
  protected readonly selected = linkedSignal<Kind, string | null>({ source: this.kind, computation: () => null });
  protected readonly code = linkedSignal<string | null, string>({ source: this.selected, computation: () => '' });
  protected readonly language = signal('pl');
  protected readonly own = computed(() => this.find(this.selected() ?? '', this.language()));
  private readonly stored = computed(() => textsOf(this.own()), { equal: sameTexts });
  protected readonly texts = linkedSignal({
    source: () => ({ selected: this.selected(), language: this.language(), stored: this.stored() }),
    computation: ({ stored }) => stored,
  });
  protected readonly unsaved = computed(() => this.selected() !== null && (!sameTexts(this.texts(), this.stored()) || !!this.code()));

  protected readonly usage = resource({
    params: () => (this.kind() === 'terms' && this.selected() ? this.selected()! : undefined),
    loader: async ({ params: code, abortSignal }) =>
      (await ok(this.api.get('/v1/materials/editorial/where-used', { params: { query: { kind: 'term', code } }, signal: abortSignal }))).items,
  });
  protected readonly uses = computed(() => (this.usage.hasValue() ? usagesOf(this.usage.value()) : []));

  protected readonly busy = signal(false);
  protected readonly error = linkedSignal<unknown, unknown>({
    source: () => ({ selected: this.selected(), language: this.language() }),
    computation: () => null,
  });

  private find(code: string, language: string): Entry | undefined {
    return this.all().find(entry => entry.code === code && entry.language === language);
  }

  async canLeave(): Promise<boolean> {
    return !this.unsaved() || this.ask.abandon();
  }

  protected warn(event: Event): void {
    if (this.unsaved()) event.preventDefault();
  }

  protected async select(code: string): Promise<void> {
    if (code !== this.selected() && (await this.canLeave())) this.selected.set(code);
  }

  protected async show(language: string): Promise<void> {
    if (language !== this.language() && (await this.canLeave())) this.language.set(language);
  }

  protected edit(change: Partial<Texts>): void {
    this.texts.update(texts => ({ ...texts, ...change }));
  }

  protected async pickPhoto(): Promise<void> {
    const photo = await this.picker().pick('image');
    if (photo) this.edit({ photoMediaCode: photo.code });
  }

  protected async save(): Promise<void> {
    const code = this.selected() || this.code();
    // Saving under a code that exists would replace another position.
    if (!this.selected() && this.all().some(entry => entry.code === code)) {
      this.error.set(`Kod „${code}” już istnieje. Wybierz go z listy albo podaj inny.`);
      return;
    }
    await this.run(async () => {
      const language = this.language();
      await this.put(code, language);
      const others = this.all().filter(entry => entry.code !== code || entry.language !== language);
      this.entries.set([...others, { code, language, ...this.texts() }]);
      this.selected.set(code);
    });
  }

  private put(code: string, language: string): Promise<unknown> {
    const params = { path: { code, language } };
    const { name, definition, title, bio, photoMediaCode } = this.texts();
    switch (this.kind()) {
      case 'tags':
        return ok(this.api.put('/v1/materials/editorial/tags/{code}/{language}', { params, body: { name } }));
      case 'terms':
        return ok(this.api.put('/v1/materials/editorial/terms/{code}/{language}', { params, body: { name, definition } }));
      case 'persons':
        return ok(
          this.api.put('/v1/materials/editorial/persons/{code}/{language}', {
            params,
            body: { name, title: title.trim() || undefined, bio: bio.trim() || undefined, photoMediaCode: photoMediaCode || undefined },
          }),
        );
    }
  }

  private drop(code: string, language: string): Promise<unknown> {
    const params = { path: { code, language } };
    switch (this.kind()) {
      case 'tags':
        return ok(this.api.delete('/v1/materials/editorial/tags/{code}/{language}', { params }));
      case 'terms':
        return ok(this.api.delete('/v1/materials/editorial/terms/{code}/{language}', { params }));
      case 'persons':
        return ok(this.api.delete('/v1/materials/editorial/persons/{code}/{language}', { params }));
    }
  }

  protected async remove(): Promise<void> {
    const code = this.selected()!;
    const language = this.language();
    const answer = await this.ask.ask({
      title: `Usunąć „${this.own()?.name}” (${language.toUpperCase()})?`,
      text: 'Zniknie tylko tekst w tym języku. Używanej pozycji nie da się usunąć.',
      action: 'Usuń',
      danger: true,
    });
    if (answer === null) return;
    await this.run(async () => {
      await this.drop(code, language);
      const left = this.all().filter(entry => entry.code !== code || entry.language !== language);
      this.entries.set(left);
      if (!left.some(entry => entry.code === code)) this.selected.set(null);
    });
  }

  private async run(work: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await work();
    } catch (error) {
      this.error.set(error);
    } finally {
      this.busy.set(false);
    }
  }
}
