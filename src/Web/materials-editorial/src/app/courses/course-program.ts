import { afterNextRender, Component, computed, ElementRef, inject, Injector, input, model, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../core/icon';
import { CONTENT_TYPES, nameOf, newestOf, STATES, titleOf, type VersionName } from '../core/labels';
import { Ask } from '../core/ui';

export interface Lesson {
  contentId: string;
  type: string;
  versions: VersionName[];
}

export interface Module {
  title: string;
  lessons: Lesson[];
}

type Dragged = { module: number } | { module: number; lesson: number };

/** A place between lessons: before the lesson of this number. */
interface Place {
  module: number;
  lesson: number;
}

/** Modules of a course and their lessons, moved by a grip: with the mouse or with the arrow keys. */
@Component({
  selector: 'app-course-program',
  imports: [Icon, RouterLink],
  template: `
    @if (!reader()) {
      <h2>Program</h2>
    }
    @for (module of modules(); track $index; let at = $index) {
      <section [class.into]="filling() === at" [attr.aria-label]="module.title || 'Moduł ' + (at + 1)" (dragover)="overModule($event, at)" (drop)="drop($event)">
        <div class="module" [class.target]="moduleTarget() === at">
          @if (changeable()) {
            <button type="button" class="handle" draggable="true" title="Przeciągnij albo użyj strzałek" [attr.aria-label]="'Przesuń moduł ' + (at + 1)" (dragstart)="drag($event, { module: at })" (dragend)="stop()" (keydown.arrowup)="stepModule($event, at, -1)" (keydown.arrowdown)="stepModule($event, at, 1)"><app-icon name="grip" /></button>
            <input #title aria-label="Tytuł modułu" placeholder="Tytuł modułu" maxlength="300" [value]="module.title" (input)="change(at, { title: title.value })" />
            <button type="button" (click)="adding.emit(at)">Dodaj lekcje</button>
            <button type="button" class="icon" title="Usuń moduł" aria-label="Usuń moduł" (click)="dropModule(at)"><app-icon name="close" /></button>
          } @else {
            <h3>{{ module.title || 'Moduł bez tytułu' }}</h3>
          }
        </div>
        @for (lesson of module.lessons; track lesson.contentId; let no = $index, last = $last) {
          <div class="lesson" [class.target]="isTarget(at, no)" [class.target-after]="last && isTarget(at, no + 1)" [attr.data-lesson]="lesson.contentId" (dragover)="overLesson($event, at, no)">
            @if (changeable()) {
              <button type="button" class="handle" draggable="true" title="Przeciągnij albo użyj strzałek" [attr.aria-label]="'Przesuń lekcję: ' + name(lesson)" (dragstart)="drag($event, { module: at, lesson: no })" (dragend)="stop()" (keydown.arrowup)="step($event, at, no, -1)" (keydown.arrowdown)="step($event, at, no, 1)"><app-icon name="grip" /></button>
            }
            <span class="name">
              @if (reader()) {
                {{ name(lesson) }}
              } @else {
                <a [routerLink]="['/materials', lesson.contentId]" [queryParams]="{ language: language() }">{{ name(lesson) }}</a>
              }
              <small>{{ type(lesson) }}</small>
            </span>
            @if (!reader()) {
              <span class="small" [class.warn]="stateOf(lesson).waiting" [class.soft]="!stateOf(lesson).waiting">{{ stateOf(lesson).text }}</span>
            }
            @if (changeable()) {
              <button type="button" class="icon" title="Usuń z kursu" [attr.aria-label]="'Usuń z kursu: ' + name(lesson)" (click)="take(lesson.contentId)"><app-icon name="close" /></button>
            }
          </div>
        } @empty {
          <p class="soft empty" [class.target]="isTarget(at, 0)">Ten moduł nie ma jeszcze lekcji.</p>
        }
      </section>
    } @empty {
      <p class="soft">Kurs nie ma jeszcze modułów.</p>
    }
    @if (changeable()) {
      <button type="button" (click)="addModule()">Dodaj moduł</button>
    }
  `,
})
export class CourseProgram {
  readonly modules = model.required<Module[]>();
  readonly disabled = input(false);
  /** As the reader sees it, without anything to change. */
  readonly reader = input(false);
  readonly language = input('pl');
  /** The module the library beside adds to. */
  readonly filling = input<number | null>(null);
  /** A lesson dragged here from the library. */
  readonly incoming = input<Lesson | null>(null);
  readonly adding = output<number>();

  private readonly ask = inject(Ask);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly changeable = computed(() => !this.disabled() && !this.reader());
  private readonly dragged = signal<Dragged | null>(null);
  private readonly place = signal<Place | null>(null);
  protected readonly moduleTarget = signal<number | null>(null);

  protected name = (lesson: Lesson) => titleOf(lesson.versions);
  protected type = (lesson: Lesson) => nameOf(CONTENT_TYPES, lesson.type);
  protected isTarget = (module: number, lesson: number) => this.place()?.module === module && this.place()?.lesson === lesson;
  protected stateOf(lesson: Lesson): { text: string; waiting: boolean } {
    const state = lessonState(lesson, this.language());
    return state === 'published' ? { text: 'Opublikowana', waiting: false } : { text: state ? (STATES[state]?.label ?? state) : 'Nie ma tego języka', waiting: true };
  }

  protected change(at: number, change: Partial<Module>): void {
    this.modules.update(modules => modules.map((module, index) => (index === at ? { ...module, ...change } : module)));
  }

  protected addModule(): void {
    this.modules.set([...this.modules(), { title: '', lessons: [] }]);
    this.focus('section:last-of-type input');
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

  protected take(contentId: string): void {
    this.modules.set(withoutLesson(this.modules(), contentId));
  }

  protected drag(event: DragEvent, dragged: Dragged): void {
    event.dataTransfer?.setData('text/plain', ' ');
    this.dragged.set(dragged);
  }

  protected stop(): void {
    this.dragged.set(null);
    this.place.set(null);
    this.moduleTarget.set(null);
  }

  /** The upper half of a lesson means before it, the lower one after it. */
  protected overLesson(event: DragEvent, module: number, lesson: number): void {
    if (!this.lessonComes()) return;
    const { top, height } = (event.currentTarget as HTMLElement).getBoundingClientRect();
    this.place.set({ module, lesson: event.clientY > top + height / 2 ? lesson + 1 : lesson });
    event.preventDefault();
    event.stopPropagation();
  }

  protected overModule(event: DragEvent, module: number): void {
    const dragged = this.dragged();
    if (this.lessonComes()) this.place.set({ module, lesson: this.modules()[module].lessons.length });
    else if (dragged) this.moduleTarget.set(module);
    else return;
    event.preventDefault();
  }

  private lessonComes = () => !!this.incoming() || 'lesson' in (this.dragged() ?? {});

  protected drop(event: Event): void {
    event.preventDefault();
    const dragged = this.dragged();
    const place = this.place();
    const target = this.moduleTarget();
    const incoming = this.incoming();
    if (place && incoming) this.modules.set(withLesson(this.modules(), incoming, place));
    else if (place && dragged && 'lesson' in dragged) this.modules.set(withLesson(this.modules(), this.modules()[dragged.module].lessons[dragged.lesson], place));
    else if (dragged && target !== null) this.moveModule(dragged.module, target);
    this.stop();
  }

  private moveModule(from: number, to: number): void {
    const modules = [...this.modules()];
    modules.splice(to, 0, ...modules.splice(from, 1));
    this.modules.set(modules);
  }

  protected stepModule(event: Event, at: number, step: -1 | 1): void {
    event.preventDefault();
    const to = at + step;
    if (to < 0 || to >= this.modules().length) return;
    this.moveModule(at, to);
    this.focus(`section:nth-of-type(${to + 1}) .handle`);
  }

  /** One place up or down; from the edge of a module to the neighbouring one. */
  protected step(event: Event, at: number, no: number, step: -1 | 1): void {
    event.preventDefault();
    const modules = this.modules();
    const lesson = modules[at].lessons[no];
    const inside = no + step >= 0 && no + step < modules[at].lessons.length;
    if (!inside && !modules[at + step]) return;
    const place = inside ? { module: at, lesson: step < 0 ? no - 1 : no + 2 } : { module: at + step, lesson: step < 0 ? modules[at - 1].lessons.length : 0 };
    this.modules.set(withLesson(modules, lesson, place));
    this.focus(`[data-lesson="${lesson.contentId}"] .handle`);
  }

  /** What was moved is drawn again, so it has to get the focus back. */
  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}

export const withoutLesson = (modules: readonly Module[], contentId: string): Module[] =>
  modules.map(module => ({ ...module, lessons: module.lessons.filter(lesson => lesson.contentId !== contentId) }));

/** A course with the lesson at the place; a material is a lesson of a course only once, so it leaves the place it had. */
export function withLesson(modules: readonly Module[], lesson: Lesson, place: Place): Module[] {
  const before = modules[place.module].lessons.slice(0, place.lesson).filter(({ contentId }) => contentId !== lesson.contentId).length;
  return withoutLesson(modules, lesson.contentId).map((module, at) => (at === place.module ? { ...module, lessons: module.lessons.toSpliced(before, 0, lesson) } : module));
}

/** What a reader gets in the language counts first; otherwise the newest version. */
export function lessonState(lesson: Lesson, language: string): string | undefined {
  const published = lesson.versions.some(version => version.language === language && version.state === 'published');
  return published ? 'published' : newestOf(lesson.versions, language)?.state;
}
