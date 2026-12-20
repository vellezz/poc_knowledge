/** Labels typed one after another with commas between them, as the service keeps them: lower-case, each once. */
export function labelsOf(text: string): string[] {
  const labels = text.split(',').map(label => label.trim().replace(/\s+/g, ' ').toLocaleLowerCase('pl'));
  return [...new Set(labels.filter(Boolean))];
}

/** As many codes as the service takes in one call. */
export const CODES_AT_ONCE = 100;

export function inParts<T>(all: readonly T[], size = CODES_AT_ONCE): T[][] {
  return Array.from({ length: Math.ceil(all.length / size) }, (_, at) => all.slice(at * size, (at + 1) * size));
}
