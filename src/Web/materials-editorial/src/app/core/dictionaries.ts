import { computed, Service } from '@angular/core';
import { experiencesListResource, languagesListResource } from '../api/generated/@angular/common.gen';
import { ok } from './api';
import type { Page } from '../shared/paged';
import { personsList, tagsList, termsList, type ExperienceDto, type LanguageDto, type PersonDto, type TagDto, type TermDto } from '../api/generated';

/** Dictionaries the editors choose from; they are small, so they are read whole. */
@Service()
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
