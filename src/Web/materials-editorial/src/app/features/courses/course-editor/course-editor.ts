import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ok } from '../../../core/api';
import { type CommonForm, commonForm, commonInput } from '../../../shared/versions/common-form';
import { CommonSettings } from '../../../shared/versions/common-settings/common-settings';
import { MoreSettings } from '../../../shared/versions/more-settings/more-settings';
import { type Gap, Gaps } from '../../../shared/gaps/gaps';
import { PublishPlan } from '../../../shared/publish-plan/publish-plan';
import { remarksOf, ReviewTalk } from '../../../shared/review-talk/review-talk';
import { Problem } from '../../../shared/problem/problem';
import { VersionBar } from '../../../shared/versions/version-bar/version-bar';
import { VersionHistory } from '../../../shared/versions/version-history/version-history';
import { type VersionCalls, VersionScreen } from '../../../shared/versions/version-screen';
import { ContentEditor } from '../../../shared/editor/content-editor/content-editor';
import { type Material, MaterialLibrary } from '../../materials/material-library/material-library';
import { CourseProgram } from '../course-program/course-program';
import { type Lesson, lessonState, type Module, withLesson, withoutLesson } from '../course-plan';
import { courseVersionsConfirmTranslation, courseVersionsDiscard, courseVersionsDuplicate, courseVersionsSave, courseVersionsTransition, coursesAddVersion, coursesDelete, type CourseVersionDetail, type SaveCourseVersionInput } from '../../../api/generated';
import { courseVersionsGetResource, courseVersionsWorkflowLogResource, coursesGetResource } from '../../../api/generated/@angular/common.gen';

interface CourseForm extends CommonForm {
  modules: Module[];
}

const formOf = (version: CourseVersionDetail): CourseForm => ({
  ...commonForm(version),
  modules: version.modules.map(({ title, lessons }) => ({
    title,
    lessons: lessons.map(({ contentId, type, versions }) => ({ contentId, type, versions })),
  })),
});

const inputOf = (form: CourseForm, bodyMarkdown: string): SaveCourseVersionInput => ({
  ...form,
  ...commonInput(form),
  bodyMarkdown,
  modules: form.modules.map(({ title, lessons }) => ({ title, lessons: lessons.map(lesson => lesson.contentId) })),
});

const lessonOf = ({ id, type, versions }: Material): Lesson => ({ contentId: id, type, versions });

@Component({
  selector: 'app-course-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, PublishPlan, ReviewTalk, VersionBar, VersionHistory, ContentEditor, CourseProgram, CommonSettings, MoreSettings, MaterialLibrary, Gaps, Problem, RouterLink],
  templateUrl: './course-editor.html',
  styleUrl: './course-editor.scss',
})
export class CourseEditor extends VersionScreen<CourseVersionDetail, CourseForm> {
  readonly courseId = input.required<string>();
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

  protected readonly version = courseVersionsGetResource(() => ({ path: { id: this.versionId() } }));
  protected readonly subject = coursesGetResource(() => ({ path: { id: this.courseId() } }));
  /** Read when looked at, and again after every change of the state. */
  protected readonly log = courseVersionsWorkflowLogResource(() => (this.stored()?.state ? { path: { id: this.versionId() } } : undefined));
  protected readonly remarks = computed(() => (this.log.hasValue() ? remarksOf(this.versionId(), this.log.value().items) : null));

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
        courseVersionsSave({
          ...this.place(), headers: { 'If-Match': `"${rowVersion}"` },
          body: inputOf(form, markdown),
        }),
      ),
    transition: body => ok(courseVersionsTransition({ ...this.place(), body })),
    create: language =>
      ok(
        coursesAddVersion({
          path: { id: this.courseId() },
          body: { language, fromVersionId: this.versionId() },
        }),
      ),
    confirmTranslation: () => ok(courseVersionsConfirmTranslation(this.place())),
    discard: () => ok(courseVersionsDiscard(this.place())),
    remove: () => ok(coursesDelete({ path: { id: this.courseId() } })),
    duplicate: async () => {
      const { courseId, versionId } = await ok(courseVersionsDuplicate(this.place()));
      return { owner: courseId, versionId };
    },
  };

  private place = () => ({ path: { id: this.versionId() } });
}
