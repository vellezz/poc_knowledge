import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Schemas } from '../../core/api';

export interface Usage {
  title: string;
  link: string[] | null;
}

/** Places to show for the answer of "where used"; withdrawn versions do not count and a version is named once. */
export function usagesOf(items: readonly Schemas['WhereUsedItem'][]): Usage[] {
  const places = new Map<string, Usage>();
  for (const item of items) {
    if (item.state === 'withdrawn') continue;
    places.set(item.versionId ?? `${item.personCode}/${item.language}`, usageOf(item));
  }
  return [...places.values()];
}

function usageOf(item: Schemas['WhereUsedItem']): Usage {
  const kind = item.courseId ? 'Kurs: ' : '';
  const title = `${kind}${item.title || 'Bez tytułu'}${item.language ? ` (${item.language.toUpperCase()})` : ''}`;
  if (item.contentId && item.versionId) return { title, link: ['/materials', item.contentId, item.versionId] };
  if (item.courseId && item.versionId) return { title, link: ['/courses', item.courseId, item.versionId] };
  return { title, link: null };
}

@Component({
  selector: 'app-usages',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  host: { class: 'field' },
  templateUrl: './usages.html',
})
export class Usages {
  readonly uses = input.required<readonly Usage[]>();
  readonly loading = input(false);
  readonly empty = input.required<string>();
}
