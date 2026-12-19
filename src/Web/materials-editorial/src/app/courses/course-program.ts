import { Component, computed, inject, input, model, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Dictionaries } from '../core/dictionaries';
import { CONTENT_TYPES, nameOf, newestOf, titleOf, type VersionName } from '../core/labels';
import { Ask, StateBadge } from '../core/ui';
import { ContentPicker } from '../materials/content-picker';

export interface Lesson {
  contentId: string;
  type: string;
  versions: VersionName[];
}

export interface Module {
  title: string;
  lessons: Lesson[];
}

/** Modules of a course and their lessons. */
@Component({
  selector: 'app-course-program',
  imports: [StateBadge, ContentPicker, RouterLink],
  template: `
    @for (module of modules(); track $index; let at = $index, first = $first, last = $last) {
      <section class="card" [attr.aria-label]="module.title || 'Moduł ' + (at + 1)">
        <div class="row">
          <input #title class="grow module-title" aria-label="Tytuł modułu" placeholder="Tytuł modułu" maxlength="300" [readonly]="disabled()" [value]="module.title" (input)="change(at, { title: title.value })" />
          <span class="muted">Lekcje: {{ module.lessons.length }}</span>
          @if (!disabled()) {
            <button type="button" aria-label="Przesuń moduł w górę" [disabled]="first" (click)="moveModule(at, -1)">↑</button>
            <button type="button" aria-label="Przesuń moduł w dół" [disabled]="last" (click)="moveModule(at, 1)">↓</button>
            <button type="button" class="danger" aria-label="Usuń moduł" (click)="dropModule(at)">✕</button>
          }
        </div>
        @for (lesson of module.lessons; track lesson.contentId; let no = $index) {
          <div class="lesson">
            <span class="no">{{ at + 1 }}.{{ no + 1 }}</span>
            <span class="grow">
              <a [routerLink]="['/materials', lesson.contentId]" [queryParams]="{ language: language() }">{{ name(lesson) }}</a>
              <small class="muted">{{ type(lesson) }}</small>
            </span>
            @for (language of languages(); track language.code) {
              <app-state [prefix]="language.code.toUpperCase() + ': '" [state]="stateIn(lesson, language.code)" />
            }
            @if (!disabled()) {
              <button type="button" aria-label="Przesuń lekcję w górę" [disabled]="first && no === 0" (click)="move(at, no, -1)">↑</button>
              <button type="button" aria-label="Przesuń lekcję w dół" [disabled]="last && no === module.lessons.length - 1" (click)="move(at, no, 1)">↓</button>
              <button type="button" class="danger" aria-label="Usuń lekcję z kursu" (click)="drop(at, no)">✕</button>
            }
          </div>
        }
        @if (!disabled()) {
          <button type="button" class="dashed" (click)="add(at)">Dodaj lekcję</button>
        }
      </section>
    } @empty {
      <p class="muted">Kurs nie ma jeszcze modułów.</p>
    }
    @if (!disabled()) {
      <button type="button" class="dashed" (click)="addModule()">Dodaj moduł</button>
    }
    <app-content-picker [taken]="taken()" takenNote="już w kursie" />
  `,
})
export class CourseProgram {
  readonly modules = model.required<Module[]>();
  readonly disabled = input(false);
  readonly language = input('pl');

  private readonly ask = inject(Ask);
  /** A material can be a lesson of a course only once. */
  protected readonly taken = computed(() => this.modules().flatMap(module => module.lessons.map(lesson => lesson.contentId)));
  private readonly picker = viewChild.required(ContentPicker);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly languages = computed(() => (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []));

  protected name = (lesson: Lesson) => titleOf(lesson.versions);
  protected type = (lesson: Lesson) => nameOf(CONTENT_TYPES, lesson.type).toLowerCase();
  protected stateIn = (lesson: Lesson, language: string) => lessonState(lesson, language);

  protected change(at: number, change: Partial<Module>): void {
    this.modules.update(modules => modules.map((module, index) => (index === at ? { ...module, ...change } : module)));
  }

  protected addModule(): void {
    this.modules.set([...this.modules(), { title: '', lessons: [] }]);
  }

  protected async dropModule(at: number): Promise<void> {
    const { title, lessons } = this.modules()[at];
    if (lessons.length) {
      const answer = await this.ask.ask({
        title: `Usunąć moduł „${title || 'bez tytułu'}”?`,
        text: `Z kursu znikną też jego lekcje (${lessons.length}). Same materiały zostaną.`,
        action: 'Usuń moduł',
        danger: true,
      });
      if (answer === null) return;
    }
    this.modules.set(this.modules().filter((_, index) => index !== at));
  }

  protected moveModule(at: number, step: -1 | 1): void {
    const modules = [...this.modules()];
    modules.splice(at + step, 0, ...modules.splice(at, 1));
    this.modules.set(modules);
  }

  protected async add(at: number): Promise<void> {
    const content = await this.picker().pick();
    if (!content) return;
    const lesson = { contentId: content.id, type: content.type, versions: content.versions };
    this.arrangeLessons(at, [...this.modules()[at].lessons, lesson]);
  }

  protected drop(at: number, no: number): void {
    this.arrangeLessons(at, this.modules()[at].lessons.filter((_, index) => index !== no));
  }

  private arrangeLessons(at: number, lessons: Lesson[]): void {
    this.modules.set(this.modules().map((module, index) => (index === at ? { ...module, lessons } : module)));
  }

  /** One place up or down; from the edge of a module to the neighbouring one. */
  protected move(at: number, no: number, step: -1 | 1): void {
    const modules = this.modules().map(module => ({ ...module, lessons: [...module.lessons] }));
    const [lesson] = modules[at].lessons.splice(no, 1);
    const target = no + step;
    if (target >= 0 && target <= modules[at].lessons.length) modules[at].lessons.splice(target, 0, lesson);
    else if (step < 0) modules[at - 1].lessons.push(lesson);
    else modules[at + 1].lessons.unshift(lesson);
    this.modules.set(modules);
  }
}

/** What a reader gets in the language counts first; otherwise the newest version. */
export function lessonState(lesson: Lesson, language: string): string | undefined {
  const published = lesson.versions.some(version => version.language === language && version.state === 'published');
  return published ? 'published' : newestOf(lesson.versions, language)?.state;
}
