import { Component, computed, inject, input, linkedSignal, resource, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { ApiError } from '../core/api-error';
import { type CommonForm, commonForm, commonInput, CommonSettings } from '../core/common-settings';
import { Dictionaries } from '../core/dictionaries';
import { Ask, Problem } from '../core/ui';
import { type Transition, VersionBar } from '../core/version-bar';
import { WorkflowLog } from '../core/workflow-log';
import { ContentEditor } from '../editor/content-editor';
import { CourseProgram, lessonState, type Module } from './course-program';

interface CourseForm extends CommonForm {
  modules: Module[];
}

const formOf = (version: Schemas['CourseVersionDetail']): CourseForm => ({
  ...commonForm(version),
  modules: version.modules.map(({ title, lessons }) => ({
    title,
    lessons: lessons.map(({ contentId, type, versions }) => ({ contentId, type, versions: versions.map(one => ({ ...one, id: '' })) })),
  })),
});

const inputOf = (form: CourseForm, bodyMarkdown: string): Schemas['SaveCourseVersionInput'] => ({
  ...form,
  ...commonInput(form),
  bodyMarkdown,
  modules: form.modules.map(({ title, lessons }) => ({ title, lessons: lessons.map(lesson => lesson.contentId) })),
});

@Component({
  selector: 'app-course-editor',
  imports: [VersionBar, ContentEditor, CourseProgram, CommonSettings, Problem, WorkflowLog],
  host: { class: 'editor-screen', '(window:beforeunload)': 'warn($event)', '(keydown.control.s)': '$event.preventDefault(); saveDraft()' },
  template: `
    <app-problem [error]="version.error()" />
    @if (stored(); as current) {
      <app-version-bar
        back="/courses"
        kind="Kurs"
        [owner]="courseId()"
        [title]="form()!.title"
        [version]="current"
        [versions]="versions()"
        [stale]="!!current.isStale"
        [editable]="draft()"
        [dirty]="dirty()"
        [busy]="busy()"
        [status]="status()"
        (titleChange)="patch({ title: $event })"
        (save)="save()"
        (act)="act($event)"
        (create)="create($event)"
      />
      <app-problem [error]="error()" [locatable]="true" (locate)="showLine($event)">
        @if (conflict()) {
          <button type="button" (click)="reload()">Wczytaj aktualną wersję</button>
        }
      </app-problem>
      @if (current.state === 'draft' && current.reviewComment) {
        <p class="comment"><strong>Komentarz recenzenta:</strong> {{ current.reviewComment }}</p>
      }
      <div class="views" role="tablist" aria-label="Część kursu">
        <button type="button" role="tab" [attr.aria-selected]="view() === 'program'" (click)="view.set('program')">Program</button>
        <button type="button" role="tab" [attr.aria-selected]="view() === 'body'" (click)="view.set('body')">Opis kursu</button>
        <button type="button" role="tab" [attr.aria-selected]="view() === 'log'" (click)="view.set('log')">Historia</button>
      </div>
      <div class="course" [hidden]="view() !== 'program'">
        <div class="course-main">
          <app-course-program [modules]="form()!.modules" [disabled]="!draft() || busy()" (modulesChange)="patch({ modules: $event })" />
        </div>
        <div class="course-side">
          <section class="card">
            <h2>Gotowość języków</h2>
            @for (language of readiness(); track language.name) {
              <div class="box">
                <strong>{{ language.name }}</strong>
                <span>{{ language.note }}</span>
              </div>
            }
            <p class="muted">Kurs można opublikować w języku dopiero wtedy, gdy każda lekcja ma w nim opublikowaną wersję.</p>
          </section>
          <section class="card">
            <h2>Ustawienia kursu</h2>
            <app-common-settings [form]="form()!" [language]="current.language" [disabled]="!draft() || busy()" (formChange)="patch($event)" />
          </section>
        </div>
      </div>
      <app-content-editor [hidden]="view() !== 'body'" [body]="current" [course]="true" [editable]="draft() && !busy()" [language]="current.language" [owner]="{ courseId: courseId() }" />
      @if (view() === 'log') {
        <div class="screen">
          <app-problem [error]="log.error()" />
          <app-workflow-log [entries]="log.hasValue() ? log.value().items : []" />
        </div>
      }
    } @else if (version.isLoading()) {
      <p class="notice">Wczytywanie…</p>
    }
  `,
})
export class CourseEditor {
  readonly courseId = input.required<string>();
  readonly versionId = input.required<string>();

  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly ask = inject(Ask);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly editor = viewChild(ContentEditor);
  protected readonly view = signal<'program' | 'body' | 'log'>('program');

  protected readonly version = resource({
    params: () => this.versionId(),
    loader: ({ params: id, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/course-versions/{id}', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly course = resource({
    params: () => this.courseId(),
    loader: ({ params: id, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/courses/{id}', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly log = resource({
    params: () => (this.view() === 'log' ? { id: this.versionId(), state: this.stored()?.state } : undefined),
    loader: ({ params: { id }, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/course-versions/{id}/workflow-log', { params: { path: { id } }, signal: abortSignal })),
  });

  protected readonly stored = computed(() => (this.version.hasValue() ? this.version.value() : undefined));
  protected readonly versions = computed(() => (this.course.hasValue() ? this.course.value().versions : []));

  private readonly storedForm = linkedSignal<CourseForm | undefined>(() => (this.stored() ? formOf(this.stored()!) : undefined));
  protected readonly form = linkedSignal<CourseForm | undefined>(() => (this.stored() ? formOf(this.stored()!) : undefined));
  private readonly rowVersion = linkedSignal(() => this.stored()?.rowVersion ?? '');

  protected readonly busy = signal(false);
  protected readonly error = linkedSignal<unknown, unknown>({ source: this.versionId, computation: () => null });
  protected readonly conflict = computed(() => this.error() instanceof ApiError && (this.error() as ApiError).code === 'concurrency_conflict');
  private readonly savedAt = linkedSignal<string, string>({ source: this.versionId, computation: () => '' });

  protected readonly draft = computed(() => this.stored()?.state === 'draft' && !this.editor()?.refusal());
  protected readonly dirty = computed(
    () => this.draft() && (!!this.editor()?.changed() || JSON.stringify(this.form()) !== JSON.stringify(this.storedForm())),
  );
  protected readonly status = computed(() => {
    if (this.busy()) return 'Zapisywanie…';
    if (this.dirty()) return 'Niezapisane zmiany';
    return this.savedAt() && `Zapisano ${this.savedAt()}`;
  });

  protected readonly readiness = computed(() => {
    const lessons = (this.form()?.modules ?? []).flatMap(module => module.lessons);
    const languages = this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : [];
    return languages.map(({ code, name }) => {
      const missing = lessons.filter(lesson => lessonState(lesson, code) !== 'published').length;
      const note = !lessons.length
        ? 'Kurs nie ma lekcji.'
        : missing
          ? `Lekcje bez opublikowanej wersji: ${missing} z ${lessons.length}.`
          : 'Każda lekcja jest opublikowana.';
      return { name, note };
    });
  });

  protected patch(change: Partial<CourseForm>): void {
    this.form.update(form => form && { ...form, ...change });
  }

  protected showLine(line: number): void {
    this.view.set('body');
    setTimeout(() => this.editor()?.showLine(line)); // the text has to be visible first
  }

  protected saveDraft(): void {
    if (this.dirty() && !this.busy()) void this.save();
  }

  /** Sends the draft; the text stays on the page whatever the answer is. */
  protected async save(): Promise<boolean> {
    const editor = this.editor();
    const form = this.form();
    if (!editor || !form) return false;
    const { markdown } = editor.written();
    return this.run(async () => {
      const saved = await ok(
        this.api.put('/v1/materials/editorial/course-versions/{id}', {
          params: { path: { id: this.versionId() }, header: { 'If-Match': `"${this.rowVersion()}"` } },
          body: inputOf(form, markdown),
        }),
      );
      this.rowVersion.set(saved.rowVersion);
      this.storedForm.set(form);
      editor.markStored(markdown);
      this.savedAt.set(new Date().toLocaleTimeString('pl', { hour: '2-digit', minute: '2-digit' }));
      this.course.reload();
    });
  }

  protected async act({ action, comment }: Transition): Promise<void> {
    if (this.dirty() && !(await this.save())) return;
    await this.run(async () => {
      await ok(
        this.api.post('/v1/materials/editorial/course-versions/{id}/transitions', {
          params: { path: { id: this.versionId() } },
          body: { action, comment: comment || undefined },
        }),
      );
      this.version.reload();
      this.course.reload();
    });
  }

  protected async create(language: string): Promise<void> {
    if (this.dirty() && !(await this.save())) return;
    await this.run(async () => {
      const created = await ok(
        this.api.post('/v1/materials/editorial/courses/{id}/versions', {
          params: { path: { id: this.courseId() } },
          body: { language, fromVersionId: this.versionId() },
        }),
      );
      this.course.reload();
      await this.router.navigate(['/courses', this.courseId(), created.id]);
    });
  }

  protected async reload(): Promise<void> {
    const answer = await this.ask.ask({
      title: 'Wczytać aktualną wersję?',
      text: 'Twoje niezapisane zmiany przepadną. Skopiuj wcześniej to, co chcesz zachować.',
      action: 'Wczytaj',
      danger: true,
    });
    if (answer === null) return;
    this.error.set(null);
    this.version.reload();
  }

  async canLeave(): Promise<boolean> {
    if (!this.dirty()) return true;
    const answer = await this.ask.ask({ title: 'Wyjść bez zapisania?', text: 'Niezapisane zmiany przepadną.', action: 'Wyjdź', danger: true });
    return answer !== null;
  }

  protected warn(event: Event): void {
    if (this.dirty()) event.preventDefault();
  }

  private async run(work: () => Promise<void>): Promise<boolean> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await work();
      return true;
    } catch (error) {
      this.error.set(error);
      return false;
    } finally {
      this.busy.set(false);
    }
  }
}
