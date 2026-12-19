import { Component, computed, inject, input, resource, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { type CommonForm, commonForm, commonInput, CommonSettings } from '../core/common-settings';
import { Dictionaries } from '../core/dictionaries';
import { Permissions } from '../core/permissions';
import { Problem } from '../core/ui';
import { type Gap, VersionBar } from '../core/version-bar';
import { type VersionCalls, VersionScreen } from '../core/version-screen';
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
    lessons: lessons.map(({ contentId, type, versions }) => ({ contentId, type, versions })),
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
  imports: [VersionBar, ContentEditor, CourseProgram, CommonSettings, Problem, WorkflowLog, RouterLink],
  template: `
    <app-problem [error]="version.error()" />
    @if (stored(); as current) {
      <app-version-bar
        back="/courses"
        kind="Kurs"
        [owner]="owner()"
        [title]="form()!.title"
        [version]="current"
        [versions]="versions()"
        [stale]="!!current.isStale"
        [editable]="draft()"
        [dirty]="dirty()"
        [busy]="busy()"
        [status]="status()"
        [missing]="missing()"
        (fill)="view.set('program')"
        [preview]="preview()"
        (previewChange)="preview.set($event)"
        (discard)="discard()"
        (remove)="remove()"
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
      @if (sourceChange(); as change) {
        <p class="comment stale">
          Wersja {{ change.language }}, z której powstało to tłumaczenie, zmieniła się.
          <a [routerLink]="[home, owner(), 'compare']" [queryParams]="{ left: change.left, right: change.right, from: versionId() }">Zobacz, co się zmieniło</a>
          @if (draft()) {
            <button type="button" [disabled]="busy()" (click)="confirmTranslation()">Tłumaczenie jest aktualne</button>
          } @else {
            Popraw tekst w nowej wersji, a potem potwierdź w niej, że tłumaczenie jest aktualne.
          }
        </p>
      }
      @if (current.state === 'draft' && current.reviewComment) {
        <p class="comment"><strong>Komentarz recenzenta:</strong> {{ current.reviewComment }}</p>
      }
      <div class="views" [hidden]="preview()" role="tablist" aria-label="Część kursu">
        <button type="button" role="tab" [attr.aria-selected]="view() === 'program'" (click)="view.set('program')">Program</button>
        <button type="button" role="tab" [attr.aria-selected]="view() === 'body'" (click)="view.set('body')">Opis kursu</button>
        <button type="button" role="tab" [attr.aria-selected]="view() === 'log'" (click)="view.set('log')">Historia</button>
      </div>
      <div class="course" [hidden]="view() !== 'program' || preview()">
        <div class="course-main">
          <app-course-program [language]="current.language" [modules]="form()!.modules" [disabled]="!draft() || busy()" (modulesChange)="patch({ modules: $event })" />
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
      <app-content-editor [hidden]="view() !== 'body' && !preview()" [preview]="preview()" [title]="form()!.title" [summary]="form()!.summary" [body]="current" [course]="true" [editable]="draft() && !busy()" [language]="current.language" [owner]="{ courseId: courseId() }" />
      @if (view() === 'log' && !preview()) {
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
export class CourseEditor extends VersionScreen<Schemas['CourseVersionDetail'], CourseForm> {
  readonly courseId = input.required<string>();

  private readonly api = inject(Api);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);
  protected readonly editor = viewChild(ContentEditor);
  protected readonly view = signal<'program' | 'body' | 'log'>('program');

  protected readonly home = '/courses';
  protected owner = () => this.courseId();
  protected formOf = formOf;
  protected canWrite = () => this.permissions.can('write');

  protected readonly version = resource({
    params: () => this.versionId(),
    loader: ({ params: id, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/course-versions/{id}', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly subject = resource({
    params: () => this.courseId(),
    loader: ({ params: id, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/courses/{id}', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly log = resource({
    params: () => (this.view() === 'log' ? { id: this.versionId(), state: this.stored()?.state } : undefined),
    loader: ({ params: { id }, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/course-versions/{id}/workflow-log', { params: { path: { id } }, signal: abortSignal })),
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

  /** The conditions of publication, as the service checks them. */
  protected readonly missing = computed<Gap[]>(() => {
    const form = this.form();
    const language = this.stored()?.language;
    if (!form || !language) return [];
    const gaps: Gap[] = [];
    if (!form.experiences.length) gaps.push({ text: 'Wybierz experience', place: 'program' });
    if (!form.modules.length) gaps.push({ text: 'Dodaj moduł z lekcją', place: 'program' });
    else if (form.modules.some(({ lessons }) => !lessons.length)) gaps.push({ text: 'Dodaj lekcję do każdego modułu', place: 'program' });
    const waiting = form.modules.flatMap(({ lessons }) => lessons).filter(lesson => lessonState(lesson, language) !== 'published').length;
    if (waiting) gaps.push({ text: `Opublikuj materiały z lekcji (${waiting})`, place: 'program', later: true });
    return gaps;
  });

  protected showLine(line: number): void {
    this.view.set('body');
    setTimeout(() => this.editor()?.showLine(line)); // the text has to be visible first
  }

  protected readonly calls: VersionCalls<CourseForm> = {
    save: (form, markdown, rowVersion) =>
      ok(
        this.api.put('/v1/materials/editorial/course-versions/{id}', {
          params: { ...this.place(), header: { 'If-Match': `"${rowVersion}"` } },
          body: inputOf(form, markdown),
        }),
      ),
    transition: body => ok(this.api.post('/v1/materials/editorial/course-versions/{id}/transitions', { params: this.place(), body })),
    create: language =>
      ok(
        this.api.post('/v1/materials/editorial/courses/{id}/versions', {
          params: { path: { id: this.courseId() } },
          body: { language, fromVersionId: this.versionId() },
        }),
      ),
    confirmTranslation: () => ok(this.api.post('/v1/materials/editorial/course-versions/{id}/confirm-translation', { params: this.place() })),
    discard: () => ok(this.api.delete('/v1/materials/editorial/course-versions/{id}', { params: this.place() })),
    remove: () => ok(this.api.delete('/v1/materials/editorial/courses/{id}', { params: { path: { id: this.courseId() } } })),
  };

  private place = () => ({ path: { id: this.versionId() } });
}
