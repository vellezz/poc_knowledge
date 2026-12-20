import { inject, Injectable, resource } from '@angular/core';
import { ok } from './api';
import type { Page } from '../shared/paged';
import { experiencesList, languagesList, personsList, tagsList, termsList, type ExperienceDto, type LanguageDto, type PersonDto, type TagDto, type TermDto } from '../api/generated';

/** Dictionaries the editors choose from; they are small, so they are read whole. */
@Injectable({ providedIn: 'root' })
export class Dictionaries {

  /** Polish first. */
  readonly languages = resource<LanguageDto[], unknown>({
    loader: async () =>
      (await ok(languagesList())).items.sort((a, b) => Number(b.code === 'pl') - Number(a.code === 'pl')),
    defaultValue: [],
  });

  readonly experiences = resource<ExperienceDto[], unknown>({
    loader: async () => (await ok(experiencesList())).items,
    defaultValue: [],
  });

  tags(language: string): Promise<TagDto[]> {
    return everyPage(cursor => ok(tagsList({ query: { language, cursor, limit: 100 } })));
  }

  persons(language: string): Promise<PersonDto[]> {
    return everyPage(cursor => ok(personsList({ query: { language, cursor, limit: 100 } })));
  }

  terms(language: string): Promise<TermDto[]> {
    return everyPage(cursor => ok(termsList({ query: { language, cursor, limit: 100 } })));
  }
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
