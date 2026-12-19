export const STATES: Record<string, { label: string; tone: string }> = {
  draft: { label: 'Szkic', tone: 'draft' },
  in_review: { label: 'W recenzji', tone: 'review' },
  approved: { label: 'Zatwierdzona', tone: 'review' },
  published: { label: 'Opublikowana', tone: 'published' },
  withdrawn: { label: 'Wycofana', tone: 'withdrawn' },
};

export const CONTENT_TYPES: Record<string, string> = { article: 'Artykuł', audio: 'Audio', video: 'Wideo' };

export const MEDIA_KINDS: Record<string, string> = { image: 'Obraz', audio: 'Audio', video: 'Wideo', attachment: 'Załącznik' };

export const MEDIA_STATES: Record<string, string> = {
  pending: 'Czeka na przetworzenie',
  uploading: 'Trwa wgrywanie',
  processing: 'Przetwarzanie',
  ready: 'Gotowy',
  failed: 'Przetwarzanie nie powiodło się',
};

export const EMBED_KINDS: Record<string, string> = { quiz: 'Quiz', exercise: 'Ćwiczenie', test: 'Test', tool: 'Narzędzie' };

export const nameOf = (names: Record<string, string>, code: string) => names[code] ?? code;

export function fileSize(bytes: number | null | undefined): string {
  if (!bytes) return '';
  const megabytes = bytes / (1024 * 1024);
  return megabytes >= 1 ? `${megabytes.toFixed(1).replace('.', ',')} MB` : `${Math.max(1, Math.round(bytes / 1024))} KB`;
}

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

/** The day of a review date, and whether a published version has passed one. */
export function reviewOf(versions: readonly { reviewDueAt?: unknown; state: string }[]): { review: string; overdue: boolean } {
  const day = (version: { reviewDueAt?: unknown }) => String(version.reviewDueAt ?? '').slice(0, 10);
  const today = new Date().toISOString().slice(0, 10);
  const published = versions.filter(version => version.state === 'published' && day(version)).map(day).sort();
  const planned = versions.filter(version => version.state !== 'withdrawn' && day(version)).map(day).sort();
  return { review: published[0] ?? planned[0] ?? '', overdue: !!published[0] && published[0] <= today };
}
