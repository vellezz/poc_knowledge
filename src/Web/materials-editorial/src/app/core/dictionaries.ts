import { inject, Injectable, resource } from '@angular/core';
import { Api, ok, type Schemas } from './api';
import type { Page } from '../shared/paged';

/** Dictionaries the editors choose from; they are small, so they are read whole. */
@Injectable({ providedIn: 'root' })
export class Dictionaries {
  private readonly api = inject(Api);

  /** Polish first. */
  readonly languages = resource<Schemas['LanguageDto'][], unknown>({
    loader: async () =>
      (await ok(this.api.get('/v1/materials/editorial/languages'))).items.sort((a, b) => Number(b.code === 'pl') - Number(a.code === 'pl')),
    defaultValue: [],
  });

  readonly experiences = resource<Schemas['ExperienceDto'][], unknown>({
    loader: async () => (await ok(this.api.get('/v1/materials/editorial/experiences'))).items,
    defaultValue: [],
  });

  tags(language: string): Promise<Schemas['TagDto'][]> {
    return everyPage(cursor => ok(this.api.get('/v1/materials/editorial/tags', { params: { query: { language, cursor, limit: 100 } } })));
  }

  persons(language: string): Promise<Schemas['PersonDto'][]> {
    return everyPage(cursor => ok(this.api.get('/v1/materials/editorial/persons', { params: { query: { language, cursor, limit: 100 } } })));
  }

  terms(language: string): Promise<Schemas['TermDto'][]> {
    return everyPage(cursor => ok(this.api.get('/v1/materials/editorial/terms', { params: { query: { language, cursor, limit: 100 } } })));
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
