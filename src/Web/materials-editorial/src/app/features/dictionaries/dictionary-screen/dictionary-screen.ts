import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal, resource, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Api, ok } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { IN_LANGUAGE, languageName } from '../../../shared/labels';
import { Permissions } from '../../../core/permissions';
import { codeFrom, contains } from '../../../shared/search';
import { Ask } from '../../../core/ask';
import { Problem } from '../../../shared/problem/problem';
import { Usages, usagesOf } from '../../../shared/usages/usages';
import { MediaLibrary, type PickedMedia } from '../../media/media-library/media-library';
import { MediaThumb } from '../../media/media-thumb/media-thumb';

type Kind = 'tags' | 'terms' | 'persons';

interface Texts {
  name: string;
  definition: string;
  title: string;
  bio: string;
  photoMediaCode: string;
}

type Entry = { code: string; language: string } & Partial<Texts>;

const KINDS: Record<Kind, { label: string; one: string; about: string }> = {
  tags: { label: 'Kategorie', one: 'kategorię', about: 'O czym jest materiał, np. Sen albo Stres. Wybierasz je w ustawieniach materiału, a czytelnik widzi je nad tytułem.' },
  terms: { label: 'Pojęcia', one: 'pojęcie', about: 'Trudne słowa. Po dotknięciu słowa w tekście czytelnik widzi wyjaśnienie.' },
  persons: { label: 'Autorzy', one: 'autora', about: 'Osoby podpisane pod tytułem: kto napisał tekst i kto go sprawdził.' },
};

const textsOf = (entry: Entry | undefined): Texts => ({
  name: entry?.name ?? '',
  definition: entry?.definition ?? '',
  title: entry?.title ?? '',
  bio: entry?.bio ?? '',
  photoMediaCode: entry?.photoMediaCode ?? '',
});

const sameTexts = (one: Texts, other: Texts) => JSON.stringify(one) === JSON.stringify(other);
const keyOf = (code: string, language: string) => `${code}/${language}`;

/** Categories, terms and authors: the names are changed in the table, the rest beside it. What is typed is saved when the field is left. */
@Component({
  selector: 'app-dictionary-screen',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive, Problem, Usages, MediaLibrary, MediaThumb],
  host: { '(window:beforeunload)': 'warn($event)' },
  templateUrl: './dictionary-screen.html',
  styleUrl: './dictionary-screen.scss',
})
export class DictionaryScreen {
  readonly kind = input.required<Kind>();

  private readonly api = inject(Api);
  private readonly ask = inject(Ask);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);

  protected readonly kinds = KINDS;
  protected readonly kindList = Object.entries(KINDS);
  protected readonly inLanguage = IN_LANGUAGE;
  protected readonly writable = computed(() => this.permissions.can('dictionaries'));
  protected readonly languages = computed(() =>
    (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []).map(({ code, name }) => ({ code, name: languageName(code, name) })),
  );

  protected readonly entries = resource({
    params: () => ({ kind: this.kind(), languages: this.languages().map(({ code }) => code) }),
    loader: async ({ params: { kind, languages } }): Promise<Entry[]> =>
      (await Promise.all(languages.map((language): Promise<Entry[]> => this.dictionaries[kind](language)))).flat(),
  });
  private readonly stored = computed(() => new Map((this.entries.hasValue() ? this.entries.value() : []).map(entry => [keyOf(entry.code, entry.language), entry])));
  /** What was typed and is not saved yet. */
  private readonly edits = linkedSignal<Kind, ReadonlyMap<string, Texts>>({ source: this.kind, computation: () => new Map() });

  protected readonly query = linkedSignal<Kind, string>({ source: this.kind, computation: () => '' });
  protected readonly rows = computed(() => {
    const codes = [...new Set([...this.stored().keys(), ...this.edits().keys()].map(key => key.split('/')[0]))];
    const names = new Map(codes.map(code => [code, this.languages().map(({ code: language }) => this.stored().get(keyOf(code, language))?.name ?? '')]));
    const first = (code: string) => names.get(code)!.find(Boolean) ?? '';
    return codes
      .filter(code => !this.query() || names.get(code)!.some(name => contains(name, this.query())))
      .sort((one, other) => first(one).localeCompare(first(other), 'pl'));
  });

  protected textsIn = (code: string, language: string): Texts => this.edits().get(keyOf(code, language)) ?? textsOf(this.stored().get(keyOf(code, language)));
  protected nameOf = (code: string) =>
    this.languages()
      .map(({ code: language }) => this.textsIn(code, language).name)
      .find(Boolean) ?? code;

  /** The name a field goes by, which does not change while it is typed into. */
  protected storedName = (code: string) =>
    this.languages()
      .map(({ code: language }) => this.stored().get(keyOf(code, language))?.name)
      .find(Boolean) ?? this.nameOf(code);

  protected readonly selected = linkedSignal<Kind, string | null>({ source: this.kind, computation: () => null });
  protected readonly language = signal('pl');
  protected readonly picking = linkedSignal({ source: () => ({ selected: this.selected(), language: this.language() }), computation: () => false });
  protected readonly inLanguages = computed(() => this.languages().filter(({ code }) => this.stored().has(keyOf(this.selected() ?? '', code))));

  /** Why what was typed in the language beside the table is not saved. */
  protected readonly lacks = computed(() => {
    const code = this.selected() ?? '';
    return this.edits().has(keyOf(code, this.language())) ? this.lacking(this.textsIn(code, this.language())) : null;
  });
  private lacking({ name, definition }: Texts): string | null {
    if (!name.trim()) return 'Wpisz nazwę w tabeli, inaczej nie zapiszemy zmian.';
    return this.kind() === 'terms' && !definition.trim() ? 'Napisz wyjaśnienie, inaczej nie zapiszemy pojęcia.' : null;
  }

  protected readonly usage = resource({
    params: () => (this.kind() === 'terms' && this.selected() ? this.selected()! : undefined),
    loader: async ({ params: code, abortSignal }) =>
      (await ok(this.api.get('/v1/materials/editorial/where-used', { params: { query: { kind: 'term', code } }, signal: abortSignal }))).items,
  });
  protected readonly uses = computed(() => (this.usage.hasValue() ? usagesOf(this.usage.value()) : []));

  protected readonly busy = signal(false);
  protected readonly saved = linkedSignal<Kind, boolean>({ source: this.kind, computation: () => false });
  protected readonly error = linkedSignal<unknown, unknown>({ source: () => ({ kind: this.kind(), selected: this.selected() }), computation: () => null });
  private work: Promise<unknown> = Promise.resolve();

  /** Saves what was typed; asks only about what cannot be saved. */
  async canLeave(): Promise<boolean> {
    await this.work;
    for (const key of this.edits().keys()) {
      const [code, language] = key.split('/');
      await this.save(code, language);
    }
    if (!this.edits().size) return true;
    if (!(await this.ask.abandon())) return false;
    this.edits.set(new Map());
    return true;
  }

  protected warn(event: Event): void {
    if (this.edits().size) event.preventDefault();
  }

  protected select(code: string, language: string): void {
    this.selected.set(code);
    this.language.set(language);
  }

  protected change(change: Partial<Texts>): void {
    this.edit(this.selected()!, this.language(), change);
  }

  protected edit(code: string, language: string, change: Partial<Texts>): void {
    const texts = { ...this.textsIn(code, language), ...change };
    const key = keyOf(code, language);
    this.saved.set(false);
    this.edits.update(edits => {
      const others = [...edits].filter(([other]) => other !== key);
      return new Map(sameTexts(texts, textsOf(this.stored().get(key))) ? others : [...others, [key, texts]]);
    });
  }

  protected async add(): Promise<void> {
    const { one } = KINDS[this.kind()];
    const name = await this.ask.ask({ title: `Dodaj ${one}`, field: { label: this.kind() === 'persons' ? 'Imię i nazwisko' : 'Nazwa po polsku', value: '' }, action: 'Dodaj' });
    if (!name) return;
    const same = [...this.stored().values()].find(entry => entry.language === 'pl' && entry.name?.toLowerCase() === name.toLowerCase());
    const code = same?.code ?? this.freeCode(name);
    this.query.set('');
    this.select(code, 'pl');
    if (same) {
      this.error.set(`„${same.name}” już jest na liście.`);
      return;
    }
    this.edit(code, 'pl', { name });
    await this.save(code, 'pl');
  }

  /** The code stays inside the panel: nobody has to think of one. */
  private freeCode(name: string): string {
    const taken = new Set([...this.stored().keys(), ...this.edits().keys()].map(key => key.split('/')[0]));
    const code = codeFrom(name) || this.kind();
    let free = code;
    for (let number = 2; taken.has(free); number++) free = `${code}-${number}`;
    return free;
  }

  protected choosePhoto([photo]: PickedMedia[]): void {
    this.picking.set(false);
    if (!photo) return;
    this.change({ photoMediaCode: photo.code });
    void this.save(this.selected()!, this.language());
  }

  protected async save(code: string, language: string): Promise<void> {
    const key = keyOf(code, language);
    const texts = this.edits().get(key);
    if (!texts || this.lacking(texts)) return;
    const kind = this.kind();
    await this.run(async () => {
      await this.put(kind, code, language, texts);
      if (this.kind() !== kind) return;
      this.entries.update(entries => [...(entries ?? []).filter(entry => keyOf(entry.code, entry.language) !== key), { code, language, ...texts }]);
      if (this.edits().get(key) === texts) this.edits.update(edits => new Map([...edits].filter(([other]) => other !== key)));
      this.saved.set(true);
    });
  }

  private put(kind: Kind, code: string, language: string, texts: Texts): Promise<unknown> {
    const params = { path: { code, language } };
    const name = texts.name.trim();
    switch (kind) {
      case 'tags':
        return ok(this.api.put('/v1/materials/editorial/tags/{code}/{language}', { params, body: { name } }));
      case 'terms':
        return ok(this.api.put('/v1/materials/editorial/terms/{code}/{language}', { params, body: { name, definition: texts.definition.trim() } }));
      case 'persons':
        return ok(
          this.api.put('/v1/materials/editorial/persons/{code}/{language}', {
            params,
            body: { name, title: texts.title.trim() || undefined, bio: texts.bio.trim() || undefined, photoMediaCode: texts.photoMediaCode || undefined },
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

  protected async remove(code: string, language: string): Promise<void> {
    const key = keyOf(code, language);
    const others = this.inLanguages().length > 1;
    const answer = await this.ask.ask({
      title: `Usunąć „${this.stored().get(key)?.name}”?`,
      text: others ? 'Zniknie tylko nazwa i opis w tym języku.' : 'Nie da się tego cofnąć.',
      action: 'Usuń',
      danger: true,
    });
    if (answer === null) return;
    await this.run(async () => {
      await this.drop(code, language);
      this.entries.update(entries => (entries ?? []).filter(entry => keyOf(entry.code, entry.language) !== key));
      this.edits.update(edits => new Map([...edits].filter(([other]) => other !== key)));
      if (!this.rows().includes(code)) this.selected.set(null);
    });
  }

  private run(work: () => Promise<void>): Promise<void> {
    const done = this.work.then(async () => {
      this.busy.set(true);
      this.error.set(null);
      try {
        await work();
      } catch (error) {
        this.error.set(error);
      } finally {
        this.busy.set(false);
      }
    });
    this.work = done;
    return done;
  }
}
