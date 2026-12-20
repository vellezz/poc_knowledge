import { ChangeDetectionStrategy, Component, computed, inject, input, resource, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { Icon } from '../../../shared/icon/icon';
import { dayOf, nameOf, titleOf, type VersionLike, versionName } from '../../../shared/labels';
import { Problem } from '../../../shared/problem/problem';
import type { Body } from '../../../shared/editor/body';
import { compareBlocks, compareText } from '../compare';

type Version = Schemas['VersionDetail'] | Schemas['CourseVersionDetail'];

/** Two versions of one material or course side by side: the settings, then the text block by block. */
@Component({
  selector: 'app-version-compare',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, Problem, Icon],
  templateUrl: './version-compare.html',
  styleUrl: './version-compare.scss',
})
export class VersionCompare {
  readonly contentId = input<string>();
  readonly courseId = input<string>();
  readonly left = input('');
  readonly right = input('');
  /** The version to go back to, when it is neither of the two: a translation of them. */
  readonly from = input('');

  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly dictionaries = inject(Dictionaries);

  protected readonly kinds = { same: 'bez zmian', changed: 'zmieniono', added: 'dodano', removed: 'usunięto' };
  protected readonly onlyChanges = signal(true);
  protected readonly home = computed(() => (this.courseId() ? '/courses' : '/materials'));
  protected readonly owner = computed(() => this.courseId() ?? this.contentId() ?? '');

  protected readonly subject = resource({
    params: () => ({ course: !!this.courseId(), id: this.owner() }),
    loader: async ({ params: { course, id }, abortSignal }): Promise<{ versions: VersionLike[] }> => {
      const options = { params: { path: { id } }, signal: abortSignal };
      return course ? ok(this.api.get('/v1/materials/editorial/courses/{id}', options)) : ok(this.api.get('/v1/materials/editorial/contents/{id}', options));
    },
  });
  private readonly versions = computed(() => (this.subject.hasValue() ? this.subject.value().versions : []));
  protected readonly title = computed(() => (this.versions().length ? titleOf(this.versions()) : 'Porównanie wersji'));
  /** Versions of the compared language, the newest first. */
  protected readonly options = computed(() => {
    const language = this.versions().find(({ id }) => id === this.right())?.language;
    return this.versions()
      .filter(version => version.language === language)
      .sort((a, b) => (b.versionNo ?? 0) - (a.versionNo ?? 0));
  });
  protected nameOfVersion = versionName;

  protected readonly pair = resource({
    params: () => ({ course: !!this.courseId(), left: this.left(), right: this.right() }),
    loader: async ({ params: { course, left, right }, abortSignal }) => {
      const [before, after] = await Promise.all([this.read(course, left, abortSignal), this.read(course, right, abortSignal)]);
      const [tags, persons] = await Promise.all([this.dictionaries.tags(after.language), this.dictionaries.persons(after.language)]);
      const names = (list: { code: string; name: string }[]) => Object.fromEntries(list.map(({ code, name }) => [code, name]));
      return { before, after, names: { tags: names(tags), persons: names(persons) } };
    },
  });

  private read(course: boolean, id: string, signal: AbortSignal): Promise<Version> {
    const options = { params: { path: { id } }, signal };
    return course
      ? ok(this.api.get('/v1/materials/editorial/course-versions/{id}', options))
      : ok(this.api.get('/v1/materials/editorial/versions/{id}', options));
  }

  protected readonly settings = computed(() => {
    if (!this.pair.hasValue()) return null;
    const { before, after, names } = this.pair.value();
    const [old, current] = [settingsOf(before, names), settingsOf(after, names)];
    return Object.keys(current)
      .filter(label => old[label] !== current[label] || !this.onlyChanges())
      .map(label => {
        const [left, right] = compareText(old[label], current[label]);
        return { label, left, right };
      });
  });

  protected readonly blocks = computed(() => {
    if (!this.pair.hasValue()) return [];
    const { before, after } = this.pair.value();
    const blocksOf = ({ bodyJson }: Version) => (JSON.parse(bodyJson) as Body).blocks;
    return compareBlocks(blocksOf(before), blocksOf(after)).filter(({ kind }) => kind !== 'same' || !this.onlyChanges());
  });

  protected open(left: string, right: string): void {
    void this.router.navigate([this.home(), this.owner(), 'compare'], { queryParams: { left, right }, queryParamsHandling: 'merge' });
  }
}

interface Names {
  tags: Record<string, string>;
  persons: Record<string, string>;
}

/** Every setting of a version as text. */
function settingsOf(version: Version, names: Names): Record<string, string> {
  const common = {
    Tytuł: version.title,
    'Krótki opis': version.summary ?? '',
    'Kto to zobaczy': [...version.experiences].sort().join(', '),
    Kategorie: [...version.tags].sort().map(code => nameOf(names.tags, code)).join(', '),
    Poziom: version.level ?? '',
    'Grupa wiekowa': version.ageBand ?? '',
    'Czas trwania (s)': String(version.durationSec ?? ''),
    'Termin przeglądu': version.reviewDueAt ? dayOf(String(version.reviewDueAt).slice(0, 10)) : '',
  };
  if ('modules' in version) {
    const program = version.modules.flatMap(({ title, lessons }) => [title, ...lessons.map(lesson => `• ${titleOf(lesson.versions)}`)]);
    return { ...common, Program: program.join('\n') };
  }
  const persons = (role: string) =>
    version.persons.filter(person => person.role === role).map(({ personCode }) => nameOf(names.persons, personCode)).join(', ');
  const followUps = version.followUps.map(
    ({ kind, code, label, role, requiredForCompletion }) => `• ${label || code} (${kind}: ${code}, ${role}${requiredForCompletion ? ', wymagane' : ''})`,
  );
  return {
    ...common,
    Autorzy: persons('author'),
    'Kto sprawdził treść': persons('reviewer'),
    'Przeczytane, gdy czytelnik dojdzie do (%)': String(version.completionPercent ?? ''),
    'Najkrótszy czas czytania (s)': String(version.completionMinSec ?? ''),
    'Wymagane quizy': [...version.requiredQuizCodes].sort().join(', '),
    'Co dalej': followUps.join('\n'),
    Źródła: version.sources.map(({ text, url, doi }) => `• ${[text, url, doi].filter(Boolean).join(', ')}`).join('\n'),
    'Najstarsza wersja aplikacji': version.minAppVersion ?? '',
  };
}

const yesNo = (value: boolean | undefined) => (value ? 'tak' : 'nie');
