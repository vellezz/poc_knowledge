import { type CommonForm, commonForm, commonInput } from '../../shared/versions/common-form';
import type { SaveVersionInput, VersionDetail } from '../../api/generated';

export interface Source {
  code: string;
  text: string;
  url: string;
  doi: string;
}

export interface FollowUp {
  kind: string;
  code: string;
  label: string;
  role: string;
  requiredForCompletion: boolean;
}

export interface MaterialForm extends CommonForm {
  completionPercent: number | null;
  completionMinSec: number | null;
  minAppVersion: string;
  persons: { personCode: string; role: string }[];
  sources: Source[];
  followUps: FollowUp[];
  requiredQuizCodes: string[];
}

export function materialForm(version: VersionDetail): MaterialForm {
  return {
    ...commonForm(version),
    completionPercent: version.completionPercent ?? null,
    completionMinSec: version.completionMinSec ?? null,
    minAppVersion: version.minAppVersion ?? '',
    persons: version.persons.map(({ personCode, role }) => ({ personCode, role })),
    sources: version.sources.map(({ code, text, url, doi }) => ({ code, text, url: url ?? '', doi: doi ?? '' })),
    followUps: version.followUps.map(({ kind, code, label, role, requiredForCompletion }) => ({
      kind,
      code,
      label: label ?? '',
      role,
      requiredForCompletion: requiredForCompletion ?? false,
    })),
    requiredQuizCodes: version.requiredQuizCodes,
  };
}

/** What is sent on save; a quiz taken out of the text no longer is a condition. */
export function materialInput(form: MaterialForm, bodyMarkdown: string, quizCodes: readonly string[]): SaveVersionInput {
  return {
    ...form,
    ...commonInput(form),
    bodyMarkdown,
    minAppVersion: form.minAppVersion.trim() || undefined,
    sources: form.sources.map(source => ({ ...source, url: source.url.trim() || undefined, doi: source.doi.trim() || undefined })),
    completionMinSec: form.completionMinSec === null ? null : Math.round(form.completionMinSec),
    followUps: form.followUps.map(followUp => ({ ...followUp, code: followUp.code.trim(), label: followUp.label.trim() || undefined })),
    requiredQuizCodes: form.requiredQuizCodes.filter(code => quizCodes.includes(code)),
  };
}
