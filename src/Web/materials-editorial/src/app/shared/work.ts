import { dayOf, IN_LANGUAGE, type VersionLike } from './labels';

type Version = VersionLike & { isStale?: boolean; reviewDueAt?: unknown; publishAt?: string | null };

const hour = (at: string) => new Date(at).toLocaleTimeString('pl', { hour: '2-digit', minute: '2-digit' });

export interface Work {
  version: string;
  reason: string;
  action: string;
  /** The state in a word or two, and how it is coloured. */
  label: string;
  tone: string;
}

/** Why a material or a course waits for someone, and the version to open; null when there is nothing to do. */
export function workOf(versions: readonly Version[]): Work | null {
  const today = new Date().toISOString().slice(0, 10);
  const inState = (state: string) => versions.find(version => version.state === state);
  const about = ({ language }: Version, text: string) => (language === 'pl' ? text : `Wersja ${IN_LANGUAGE[language] ?? language}: ${text[0].toLowerCase()}${text.slice(1)}`);
  const work = (version: Version, text: string, action: string, label: string, tone: string): Work => ({ version: version.id, reason: about(version, text), action, label, tone });

  const asked = inState('in_review');
  if (asked) return work(asked, 'Czeka na sprawdzenie.', 'Sprawdź', 'Do sprawdzenia', 'review');
  const checked = inState('approved');
  if (checked?.publishAt) return work(checked, `Opublikuje się sama ${dayOf(checked.publishAt)} o ${hour(checked.publishAt)}.`, 'Otwórz', 'Zaplanowane', 'approved');
  if (checked) return work(checked, 'Sprawdzone, czeka na publikację.', 'Dokończ', 'Sprawdzone', 'approved');
  const draft = inState('draft');
  if (draft) {
    const live = versions.some(({ language, state }) => language === draft.language && state === 'published');
    return work(draft, live ? 'Masz nieopublikowane zmiany. Czytelnicy widzą poprzednią wersję.' : 'Szkic, czytelnicy go nie widzą.', 'Dokończ', live ? 'Zmiany w szkicu' : 'Szkic', 'draft');
  }
  const published = versions.filter(({ state }) => state === 'published');
  const stale = published.find(({ isStale }) => isStale);
  if (stale) {
    const reason = `Wersja ${IN_LANGUAGE[stale.language] ?? stale.language} powstała ze starszego tekstu.`;
    return { version: stale.id, reason, action: stale.language === 'en' ? 'Popraw angielską' : 'Popraw tłumaczenie', label: 'Tłumaczenie nieaktualne', tone: 'late' };
  }
  const late = published.find(({ reviewDueAt }) => reviewDueAt && String(reviewDueAt).slice(0, 10) <= today);
  if (late) return work(late, `Termin przeglądu minął ${day(late.reviewDueAt)}. Sprawdź, czy treść jest aktualna.`, 'Przejrzyj', 'Po terminie przeglądu', 'late');
  return null;
}

const day = (date: unknown) => String(date).slice(0, 10).split('-').reverse().join('.');
