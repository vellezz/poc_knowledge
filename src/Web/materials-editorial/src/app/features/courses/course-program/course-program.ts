import { ButtonDirective } from 'primeng/button';
import { afterNextRender, ChangeDetectionStrategy, Component, computed, ElementRef, inject, Injector, input, model, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../../shared/icon/icon';
import { CONTENT_TYPES, nameOf, STATES, titleOf } from '../../../shared/labels';
import { Ask } from '../../../core/ask';
import { type Lesson, lessonState, type Module, type Place, withLesson, withoutLesson } from '../course-plan';

type Dragged = { module: number } | { module: number; lesson: number };

/** Modules of a course and their lessons, moved by a grip: with the mouse or with the arrow keys. */
@Component({
  selector: 'app-course-program',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, Icon, RouterLink],
  templateUrl: './course-program.html',
  styleUrl: './course-program.scss',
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
  readonly adding = output<number | null>();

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
  protected stateOf(lesson: Lesson): { text: string; tone: string } {
    const state = lessonState(lesson, this.language());
    return state === 'published' ? { text: 'Opublikowana', tone: 'published' } : { text: state ? (STATES[state]?.label ?? state) : 'Nie ma tego języka', tone: state ? (STATES[state]?.tone ?? 'draft') : 'late' };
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
    const filling = this.filling();
    if (filling !== null && filling >= at) this.adding.emit(filling === at ? null : filling - 1);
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
    // The library beside keeps adding to the same module, wherever it has gone.
    const filling = this.filling();
    if (filling === null) return;
    const now = filling === from ? to : filling - Number(from < filling) + Number(to <= filling - Number(from < filling));
    if (now !== filling) this.adding.emit(now);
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
