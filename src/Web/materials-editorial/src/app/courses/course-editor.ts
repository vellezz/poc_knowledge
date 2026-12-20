import { Component, computed, inject, input, resource, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { type CommonForm, commonForm, commonInput, CommonSettings, MoreSettings } from '../core/common-settings';
import { type Gap, Gaps } from '../core/gaps';
import { Problem } from '../core/ui';
import { VersionBar } from '../core/version-bar';
import { VersionHistory } from '../core/version-history';
import { type VersionCalls, VersionScreen } from '../core/version-screen';
import { ContentEditor } from '../editor/content-editor';
import { type Material, MaterialLibrary } from '../materials/material-library';
import { CourseProgram, type Lesson, lessonState, type Module, withLesson, withoutLesson } from './course-program';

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

const lessonOf = ({ id, type, versions }: Material): Lesson => ({ contentId: id, type, versions });

@Component({
  selector: 'app-course-editor',
  imports: [VersionBar, VersionHistory, ContentEditor, CourseProgram, CommonSettings, MoreSettings, MaterialLibrary, Gaps, Problem, RouterLink],
  template: `
    <app-problem [error]="version.error()" />
    @if (stored(); as current) {
      <app-version-bar
        back="/courses"
        [owner]="owner()"
        [title]="form()!.title"
        [version]="current"
        [versions]="versions()"
        [readers]="readers()"
        [editable]="draft()"
        [dirty]="dirty()"
        [busy]="busy()"
        [status]="status()"
        [saveFailed]="saveFailed()"
        [missing]="missingCount()"
        (incomplete)="showGaps()"
        (history)="history.open()"
        (discard)="discard()"
        (remove)="remove()"
        (save)="save()"
        (act)="act($event)"
        (create)="create($event)"
      />
      <app-version-history #history [home]="home" [owner]="owner()" [version]="current" [versions]="versions()" [entries]="log.hasValue() ? log.value().items : []" [error]="log.error()" (looking)="looking.set($event)" />
      <app-problem [error]="error()" [locatable]="true" (locate)="editor()?.showLine($event)">
        @if (conflict()) {
          <button type="button" (click)="reload()">Wczytaj aktualną wersję</button>
        }
      </app-problem>
      @if (sourceChange(); as change) {
        <p class="comment stale" [hidden]="layout.previewing()">
          Tekst, z którego powstało to tłumaczenie, zmienił się ({{ change.language }}).
          <a [routerLink]="[home, owner(), 'compare']" [queryParams]="{ left: change.left, right: change.right, from: versionId() }">Zobacz, co się zmieniło</a>
          @if (draft()) {
            <button type="button" [disabled]="busy()" (click)="confirmTranslation()">Tłumaczenie jest aktualne</button>
          }
        </p>
      }
      @if (current.state === 'draft' && current.reviewComment) {
        <p class="comment" [hidden]="layout.previewing()"><strong>Uwagi ze sprawdzenia:</strong> {{ current.reviewComment }}</p>
      }
      <app-content-editor [course]="true" [body]="current" [editable]="draft() && !busy()" [title]="form()!.title" [topic]="topic()" [meta]="meta()" [look]="look()" [language]="current.language" [owner]="{ courseId: courseId() }" [beside]="filling() !== null" (titleChange)="patch({ title: $event })">
        <app-course-program under [language]="current.language" [modules]="form()!.modules" [disabled]="!draft() || busy()" [reader]="layout.previewing()" [filling]="filling()" [incoming]="incoming()" (adding)="filling.set($event)" (modulesChange)="patch({ modules: $event })" />
        @if (filling() !== null) {
          <app-material-library library heading="Dodaj lekcje" [language]="current.language" [added]="added()" (picked)="add($event)" (dropped)="take($event)" (dragged)="incoming.set($event && lessonOf($event))" (closed)="filling.set(null)">
            <label>Dodaj do modułu
              <select #target (change)="filling.set(+target.value)">
                @for (module of form()!.modules; track $index) {
                  <option [value]="$index" [selected]="$index === filling()">{{ module.title || 'Moduł ' + ($index + 1) }}</option>
                }
              </select>
            </label>
          </app-material-library>
        }
        <app-gaps [gaps]="gaps()" />
        <app-common-settings [form]="form()!" [language]="current.language" [disabled]="!draft() || busy()" (formChange)="patch($event)" />
        <details>
          <summary>Więcej ustawień</summary>
          <div><app-more-settings [form]="form()!" [disabled]="!draft() || busy()" (formChange)="patch($event)" /></div>
        </details>
      </app-content-editor>
    } @else if (version.isLoading()) {
      <p class="notice">Wczytywanie…</p>
    }
  `,
})
export class CourseEditor extends VersionScreen<Schemas['CourseVersionDetail'], CourseForm> {
  readonly courseId = input.required<string>();

  private readonly api = inject(Api);
  protected readonly editor = viewChild(ContentEditor);

  protected readonly home = '/courses';
  protected owner = () => this.courseId();
  protected formOf = formOf;
  protected lessonOf = lessonOf;

  /** The module that gets lessons from the library beside; null when the library is closed. */
  protected readonly filling = signal<number | null>(null);
  protected readonly incoming = signal<Lesson | null>(null);
  protected readonly added = computed(() => (this.form()?.modules ?? []).flatMap(({ lessons }) => lessons.map(({ contentId }) => contentId)));
  protected readonly meta = computed(() => {
    const modules = this.form()?.modules ?? [];
    return `Moduły: ${modules.length}, lekcje: ${this.added().length}`;
  });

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
    params: () => (this.looking() ? { id: this.versionId(), state: this.stored()?.state } : undefined),
    loader: ({ params: { id }, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/course-versions/{id}/workflow-log', { params: { path: { id } }, signal: abortSignal })),
  });

  /** The conditions of publication, as the service checks them. */
  protected readonly missing = computed<Gap[]>(() => {
    const form = this.form();
    const language = this.stored()?.language;
    if (!form || !language) return [];
    const gaps = this.textGaps();
    gaps.push({ text: 'Dodaj moduł z lekcjami', done: !!form.modules.length });
    const empty = form.modules.findIndex(({ lessons }) => !lessons.length);
    if (empty >= 0) gaps.push({ text: `Dodaj lekcje do modułu „${form.modules[empty].title || empty + 1}”`, go: () => this.filling.set(empty) });
    const waiting = form.modules.flatMap(({ lessons }) => lessons).filter(lesson => lessonState(lesson, language) !== 'published').length;
    if (waiting) gaps.push({ text: `Opublikuj materiały z lekcji. Czeka ich ${waiting}.`, later: true });
    return gaps;
  });

  protected add(material: Material): void {
    const module = this.filling();
    const modules = this.form()?.modules;
    if (module === null || !modules?.[module]) return;
    this.patch({ modules: withLesson(modules, lessonOf(material), { module, lesson: modules[module].lessons.length }) });
  }

  protected take(contentId: string): void {
    this.patch({ modules: withoutLesson(this.form()!.modules, contentId) });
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
