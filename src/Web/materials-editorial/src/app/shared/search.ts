export interface Piece {
  text: string;
  found: boolean;
}

/** Small letters without marks; the length stays the same, so places in both texts are the same. */
const folded = (text: string) =>
  [...text.toLowerCase()].map(letter => (letter === 'ł' ? 'l' : letter.normalize('NFD')[0])).join('');

/** A text cut at the places that match what is looked for, also written without Polish letters. */
export function matched(text: string, query: string): Piece[] {
  const wanted = folded(query.trim());
  const whole = folded(text);
  if (!wanted || whole.length !== text.length) return [{ text, found: false }];
  const pieces: Piece[] = [];
  let from = 0;
  for (let at = whole.indexOf(wanted); at >= 0; at = whole.indexOf(wanted, from)) {
    if (at > from) pieces.push({ text: text.slice(from, at), found: false });
    from = at + wanted.length;
    pieces.push({ text: text.slice(at, from), found: true });
  }
  if (from < text.length) pieces.push({ text: text.slice(from), found: false });
  return pieces;
}

export const contains = (text: string, query: string) => folded(text).includes(folded(query.trim()));

/** A name as a code: small letters, digits and hyphens. */
export const codeFrom = (name: string) =>
  folded(name)
    .replace(/[^a-z0-9]+/g, '-')
    .slice(0, 60)
    .replace(/^-+|-+$/g, '');
