import { computed, resource, Injectable, type ResourceRef, type Signal } from '@angular/core';
import { experiencesListResource, languagesListResource } from '../api/generated/@angular/common.gen';
import { ok } from './api';
import type { Page } from '../shared/paged';
import { personsList, tagsList, termsList, type ExperienceDto, type LanguageDto, type PersonDto, type TagDto, type TermDto } from '../api/generated';

/** A dictionary of one language, read whole: empty until it comes, and whenever no language is given. */
export interface Listed<T> {
  readonly items: Signal<T[]>;
  readonly error: Signal<Error | undefined>;
  readonly loading: Signal<boolean>;
}

export type DictionaryKind = 'tags' | 'persons' | 'terms';
type Coded = { code: string; language: string };

const PAGES: Record<DictionaryKind, (language: string, cursor: string | undefined) => Promise<Page<Coded>>> = {
  tags: (language, cursor) => ok(tagsList({ query: { language, cursor, limit: 100 } })),
  persons: (language, cursor) => ok(personsList({ query: { language, cursor, limit: 100 } })),
  terms: (language, cursor) => ok(termsList({ query: { language, cursor, limit: 100 } })),
};

/** Dictionaries the editors choose from; they are small, so they are read whole. */
@Injectable({ providedIn: 'root' })
export class Dictionaries {
  // Without options the generated function asks for nothing.
  private readonly languageList = languagesListResource(() => ({}));
  private readonly experienceList = experiencesListResource(() => ({}));

  /** Polish first. */
  readonly languages = computed<LanguageDto[]>(() =>
    this.languageList.hasValue() ? [...this.languageList.value().items].sort((a, b) => Number(b.code === 'pl') - Number(a.code === 'pl')) : [],
  );
  /** Without the languages and the experiences nothing can be created or narrowed. */
  readonly failed = computed(() => !!this.languageList.error() || !!this.experienceList.error());

  reload(): void {
    this.languageList.reload();
    this.experienceList.reload();
  }

  readonly experiences = computed<ExperienceDto[]>(() => (this.experienceList.hasValue() ? this.experienceList.value().items : []));

  /** One dictionary in several languages at once, for the screen that edits it; what was read can be corrected in place. */
  whole<E extends Coded>(of: () => { kind: DictionaryKind; languages: string[] }): ResourceRef<E[] | undefined> {
    return resource({
      params: of,
      loader: async ({ params: { kind, languages } }) =>
        (await Promise.all(languages.map(language => everyPage(cursor => PAGES[kind](language, cursor))))).flat() as E[],
    });
  }

  // The three below are called where a component is made, like any other resource, and live as long as it does.
  tags(language: () => string | undefined): Listed<TagDto> {
    return listed(language, (language, cursor) => ok(tagsList({ query: { language, cursor, limit: 100 } })));
  }

  persons(language: () => string | undefined): Listed<PersonDto> {
    return listed(language, (language, cursor) => ok(personsList({ query: { language, cursor, limit: 100 } })));
  }

  terms(language: () => string | undefined): Listed<TermDto> {
    return listed(language, (language, cursor) => ok(termsList({ query: { language, cursor, limit: 100 } })));
  }
}

function listed<T>(language: () => string | undefined, load: (language: string, cursor: string | undefined) => Promise<Page<T>>): Listed<T> {
  const list = resource({ params: language, loader: ({ params }) => everyPage(cursor => load(params, cursor)) });
  return { items: computed(() => (list.hasValue() ? list.value() : [])), error: list.error, loading: list.isLoading };
}

async function everyPage<T>(load: (cursor: string | undefined) => Promise<Page<T>>): Promise<T[]> {
  const items: T[] = [];
  let cursor: string | undefined;
  do {
    const page = await load(cursor);
    items.push(...page.items);
    cursor = page.nextCursor ?? undefined;
  } while (cursor);
  return items;
}
