import { ChangeDetectionStrategy, Component, computed, debounced, inject, input, output, resource, signal } from '@angular/core';
import { form, FormField } from '@angular/forms/signals';
import { ok } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { Icon } from '../../../shared/icon/icon';
import { CONTENT_TYPES, experiencesOf, nameOf, newestOf, STATES, titleOf } from '../../../shared/labels';
import { paged } from '../../../shared/paged';
import { matched } from '../../../shared/search';
import { Problem } from '../../../shared/problem/problem';
import { contentsList, type ContentListItem } from '../../../api/generated';
import { versionsGetResource } from '../../../api/generated/@angular/common.gen';

export type Material = ContentListItem;

const BEGINNING = 700;

/** Materials to choose from, on the right of what is being edited. With `added` it stays open and marks those already taken. */
@Component({
  selector: 'app-material-library',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, Problem, FormField],
  host: { class: 'shelf' },
  templateUrl: './material-library.html',
  styleUrl: './material-library.scss',
})
export class MaterialLibrary {
  readonly heading = input.required<string>();
  readonly language = input('pl');
  /** Materials already in the course; without them one material is chosen and the library closes. */
  readonly added = input<readonly string[]>();
  readonly picked = output<Material>();
  readonly dropped = output<string>();
  /** The material being dragged to an exact place, or null when it is over. */
  readonly dragged = output<Material | null>();
  readonly closed = output<void>();
  private readonly dictionaries = inject(Dictionaries);

  protected readonly types = Object.entries(CONTENT_TYPES);
  protected readonly query = signal('');
  protected readonly tag = signal('');
  protected readonly type = signal('');
  protected readonly experience = signal('');
  protected readonly published = signal(false);
  protected readonly fields = { query: form(this.query), tag: form(this.tag), type: form(this.type), experience: form(this.experience), published: form(this.published) };
  protected readonly opened = signal('');
  private readonly settled = debounced(this.query, 300);

  private readonly tagList = resource({ params: () => this.language(), loader: ({ params }) => this.dictionaries.tags(params) });
  protected readonly tags = computed(() => (this.tagList.hasValue() ? this.tagList.value() : []));
  protected readonly experiences = computed(() => this.dictionaries.experiences());
  protected readonly filtered = computed(() => !!(this.query() || this.tag() || this.type() || this.experience() || this.published()));

  protected readonly list = paged(
    () => ({
      q: this.settled.value().trim() || undefined,
      tag: this.tag() || undefined,
      type: this.type() || undefined,
      experience: this.experience() || undefined,
      ...(this.published() ? { state: 'published', language: this.language() } : {}),
    }),
    (filter, cursor, signal) => ok(contentsList({ query: { ...filter, cursor, limit: 20 }, signal })),
  );

  protected readonly rows = computed(() => {
    const tags = new Map(this.tags().map(({ code, name }) => [code, name]));
    return this.list.items().map(material => {
      const name = titleOf(material.versions);
      const version = newestOf(material.versions, this.language()) ?? material.versions[0];
      const topics = (version?.tags ?? []).map(code => tags.get(code) ?? code).join(', ');
      const state = version ? STATES[version.state]?.label : '';
      return {
        id: material.id,
        material,
        name,
        title: matched(name, this.settled.value()),
        note: [nameOf(CONTENT_TYPES, material.type), topics, experiencesOf(material.versions, this.experiences()), state].filter(Boolean).join(', '),
        taken: !!this.added()?.includes(material.id),
      };
    });
  });
  protected readonly summary = computed(() => {
    if (this.list.loading()) return 'Szukam…';
    const count = this.rows().length;
    if (!count) return 'Nic nie pasuje. Zmień słowo albo wyczyść filtry.';
    return this.list.hasMore() ? `Pierwsze ${count}, jest ich więcej.` : `Znaleziono: ${count}`;
  });

  private readonly shown = computed(() => {
    const material = this.list.items().find(({ id }) => id === this.opened());
    return (material && (newestOf(material.versions, this.language()) ?? material.versions[0])?.id) || undefined;
  });
  private readonly text = versionsGetResource(() => (this.shown() ? { path: { id: this.shown()! } } : undefined));
  protected readonly beginning = computed(() => {
    if (this.text.isLoading()) return 'Wczytywanie…';
    const text = this.text.hasValue() ? this.text.value().bodyText : '';
    return text.length > BEGINNING ? `${text.slice(0, BEGINNING)}…` : text || 'Nie ma jeszcze tekstu.';
  });

  protected clear(): void {
    this.query.set('');
    this.tag.set('');
    this.type.set('');
    this.experience.set('');
    this.published.set(false);
  }

  protected drag(event: DragEvent, material: Material): void {
    event.dataTransfer?.setData('text/plain', titleOf(material.versions));
    this.dragged.emit(material);
  }
}
