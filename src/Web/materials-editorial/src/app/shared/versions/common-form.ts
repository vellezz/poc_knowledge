

/** What a version of a material and of a course have in common, apart from the title and the body. */
export interface CommonForm {
  title: string;
  summary: string;
  durationSec: number | null;
  level: string;
  ageBand: string;
  reviewDueAt: string;
  experiences: string[];
  tags: string[];
}

interface StoredCommon {
  title: string;
  summary?: string | null;
  durationSec?: number | null;
  level?: string | null;
  ageBand?: string | null;
  reviewDueAt?: unknown;
  experiences: string[];
  tags: string[];
}

export const commonForm = (version: StoredCommon): CommonForm => ({
  title: version.title,
  summary: version.summary ?? '',
  durationSec: version.durationSec ?? null,
  level: version.level ?? '',
  ageBand: version.ageBand ?? '',
  reviewDueAt: String(version.reviewDueAt ?? '').slice(0, 10),
  experiences: version.experiences,
  tags: version.tags,
});

/** An empty field means no value. */
export const commonInput = (form: CommonForm) => ({
  ...form,
  summary: form.summary.trim() || undefined,
  level: form.level.trim() || undefined,
  ageBand: form.ageBand.trim() || undefined,
  reviewDueAt: form.reviewDueAt || null,
});

/** The number in a field, or null when it is empty. */
export const numberIn = (field: HTMLInputElement) => (field.value === '' || Number.isNaN(field.valueAsNumber) ? null : field.valueAsNumber);
