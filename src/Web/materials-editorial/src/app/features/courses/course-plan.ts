import { newestOf, type VersionName } from '../../shared/labels';

/** A place between lessons: before the lesson of this number. */
export interface Place {
  module: number;
  lesson: number;
}

export interface Lesson {
  contentId: string;
  type: string;
  versions: VersionName[];
}

export interface Module {
  title: string;
  lessons: Lesson[];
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
