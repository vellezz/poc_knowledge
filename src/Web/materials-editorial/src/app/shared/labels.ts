export const STATES: Record<string, { label: string; tone: string }> = {
  draft: { label: 'Szkic', tone: 'draft' },
  in_review: { label: 'Czeka na sprawdzenie', tone: 'review' },
  approved: { label: 'Sprawdzone', tone: 'approved' },
  published: { label: 'Opublikowane', tone: 'published' },
  withdrawn: { label: 'Wycofane', tone: 'withdrawn' },
};

const OF_VERSION: Record<string, string> = { draft: 'szkic', in_review: 'czeka na sprawdzenie', approved: 'sprawdzona', published: 'opublikowana', withdrawn: 'wycofana' };

export const versionName = ({ versionNo, state }: VersionLike) => `Wersja ${versionNo}, ${nameOf(OF_VERSION, state)}`;

export const CONTENT_TYPES: Record<string, string> = { article: 'Artykuł', audio: 'Audio', video: 'Wideo' };

export const MEDIA_KINDS: Record<string, string> = { image: 'Obraz', audio: 'Nagranie', video: 'Wideo', attachment: 'Plik do pobrania' };

export const MEDIA_STATES: Record<string, string> = {
  pending: 'W przygotowaniu',
  uploading: 'Trwa wgrywanie',
  processing: 'W przygotowaniu',
  ready: 'Gotowy',
  failed: 'Nie udało się przygotować',
};

export const EMBED_KINDS: Record<string, string> = { quiz: 'Quiz', exercise: 'Ćwiczenie', test: 'Test', tool: 'Narzędzie' };

const LANGUAGES: Record<string, string> = { pl: 'Polski', en: 'Angielski' };

export const IN_LANGUAGE: Record<string, string> = { pl: 'po polsku', en: 'po angielsku' };

/** The dictionary keeps each language under its own name. */
export const languageName = (code: string, name = code) => LANGUAGES[code] ?? name;

export const dayOf = (at: string) => new Date(at).toLocaleDateString('pl', { day: 'numeric', month: 'long', year: 'numeric' });

/** A day said shortly: without the year as long as it is this one. */
export function shortDay(at: string): string {
  const date = new Date(at);
  const sameYear = date.getFullYear() === new Date().getFullYear();
  return date.toLocaleDateString('pl', { day: 'numeric', month: 'short', ...(sameYear ? {} : { year: 'numeric' }) });
}

export const nameOf = (names: Record<string, string>, code: string) => names[code] ?? code;

export function fileSize(bytes: number | null | undefined): string {
  if (!bytes) return '';
  const megabytes = bytes / (1024 * 1024);
  return megabytes >= 1 ? `${megabytes.toFixed(1).replace('.', ',')} MB` : `${Math.max(1, Math.round(bytes / 1024))} KB`;
}

/** The length of a recording: 4:05, or 1:02:03 from an hour on. */
export function playTime(seconds: number | null | undefined): string {
  if (!seconds) return '';
  const two = (value: number) => String(value).padStart(2, '0');
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  return hours ? `${hours}:${two(minutes)}:${two(seconds % 60)}` : `${minutes}:${two(seconds % 60)}`;
}

/** Today as the service writes a day. */
export const today = () => new Date().toLocaleDateString('sv');

/** What names a version; a lesson of a course comes without ids of its versions. */
export interface VersionName {
  language: string;
  versionNo?: number;
  state: string;
  title: string;
}

export interface VersionLike extends VersionName {
  id: string;
}

/** The newest version of a language: the one the panel opens. */
export function newestOf<T extends VersionName>(versions: readonly T[], language: string): T | undefined {
  return versions
    .filter(version => version.language === language)
    .reduce<T | undefined>((newest, version) => ((newest?.versionNo ?? -1) >= (version.versionNo ?? 0) ? newest : version), undefined);
}

/** The title to show for a whole material or course: Polish first. */
export function titleOf(versions: readonly VersionName[]): string {
  const version = newestOf(versions, 'pl') ?? newestOf(versions, versions[0]?.language ?? '');
  return version?.title || 'Bez tytułu';
}

/** Experiences of the versions in use, by name. */
export function experiencesOf(versions: readonly { experiences: string[]; state: string }[], names: readonly { code: string; name: string }[]): string {
  const codes = new Set(versions.filter(({ state }) => state !== 'withdrawn').flatMap(({ experiences }) => experiences));
  return [...codes].map(code => names.find(one => one.code === code)?.name ?? code).join(', ');
}

/** What the service itself writes in the log of a version, in words. */
const SYSTEM_COMMENTS: Record<string, string> = {
  superseded: 'Zastąpiona nowszą wersją.',
  deleted: 'Usunięto razem z całością.',
  scheduled: 'Opublikowano w zaplanowanym terminie.',
};

export const commentText = (comment: string | null | undefined): string => (comment ? (SYSTEM_COMMENTS[comment] ?? comment) : '');
