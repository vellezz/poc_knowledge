import type { Block, ListItem, Picture, Span } from '../../shared/editor/body';

/** Two lists set side by side, equal items next to each other (the longest common subsequence). */
export function align<T>(left: readonly T[], right: readonly T[], same: (one: T, other: T) => boolean): [T | undefined, T | undefined][] {
  const common = Array.from({ length: left.length + 1 }, () => new Uint32Array(right.length + 1));
  for (let i = left.length - 1; i >= 0; i--)
    for (let j = right.length - 1; j >= 0; j--)
      common[i][j] = same(left[i], right[j]) ? common[i + 1][j + 1] + 1 : Math.max(common[i + 1][j], common[i][j + 1]);
  const pairs: [T | undefined, T | undefined][] = [];
  let i = 0;
  let j = 0;
  while (i < left.length || j < right.length) {
    if (i < left.length && j < right.length && same(left[i], right[j])) pairs.push([left[i++], right[j++]]);
    else if (j >= right.length || (i < left.length && common[i + 1][j] >= common[i][j + 1])) pairs.push([left[i++], undefined]);
    else pairs.push([undefined, right[j++]]);
  }
  return pairs;
}

export interface Piece {
  text: string;
  changed: boolean;
}

export interface Row {
  kind: 'same' | 'changed' | 'added' | 'removed';
  label: string;
  left: Piece[];
  right: Piece[];
  /** The words are the same, only the formatting is not. */
  formatting?: boolean;
}

/** The blocks of two texts side by side. A block that took the place of another of its type counts as changed. */
export function compareBlocks(left: readonly Block[], right: readonly Block[]): Row[] {
  const rows: Row[] = [];
  let removed: Block[] = [];
  let added: Block[] = [];
  const flush = () => {
    for (let at = 0; at < Math.max(removed.length, added.length); at++) rows.push(...rowsOf(removed[at], added[at]));
    removed = [];
    added = [];
  };
  const keys = new Map([...left, ...right].map(block => [block, keyOf(block)]));
  for (const [one, other] of align(left, right, (a, b) => keys.get(a) === keys.get(b))) {
    if (one && other) {
      flush();
      rows.push({ kind: 'same', label: LABELS[one.type], left: whole(describe(one)), right: whole(describe(other)) });
    } else if (one) removed.push(one);
    else if (other) added.push(other);
  }
  flush();
  return rows;
}

function rowsOf(one: Block | undefined, other: Block | undefined): Row[] {
  if (one && other && one.type === other.type) {
    const [left, right] = compareText(describe(one), describe(other));
    return [{ kind: 'changed', label: LABELS[one.type], left, right, formatting: describe(one) === describe(other) }];
  }
  const rows: Row[] = [];
  if (one) rows.push({ kind: 'removed', label: LABELS[one.type], left: whole(describe(one)), right: [] });
  if (other) rows.push({ kind: 'added', label: LABELS[other.type], left: [], right: whole(describe(other)) });
  return rows;
}

/** Both texts with the words that are not in the other one marked. */
export function compareText(left: string, right: string): [Piece[], Piece[]] {
  const words = (text: string) => text.split(/(\s+)/).filter(Boolean);
  const pairs = align(words(left), words(right), (one, other) => one === other);
  const side = (at: 0 | 1) => {
    const pieces: Piece[] = [];
    for (const pair of pairs) {
      const text = pair[at];
      if (text === undefined) continue;
      const changed = pair[0] !== pair[1];
      const last = pieces[pieces.length - 1];
      if (last?.changed === changed) last.text += text;
      else pieces.push({ text, changed });
    }
    return pieces;
  };
  return [side(0), side(1)];
}

const whole = (text: string): Piece[] => [{ text, changed: false }];

/** Ids of elements do not matter to a reader. */
const keyOf = (block: Block) => JSON.stringify(block, (name, value) => (name === 'id' ? undefined : value));

const LABELS: Record<Block['type'], string> = {
  heading: 'Nagłówek',
  paragraph: 'Akapit',
  list: 'Lista',
  quote: 'Cytat',
  image: 'Obraz',
  divider: 'Linia',
  table: 'Tabela',
  callout: 'Ramka',
  steps: 'Kroki',
  takeaways: 'Wnioski',
  checklist: 'Lista do odhaczania',
  expandable: 'Rozwijany fragment',
  faq: 'Pytania i odpowiedzi',
  gallery: 'Galeria',
  video: 'Wideo',
  audio: 'Audio',
  stat: 'Liczba',
  attachment: 'Załącznik',
  content: 'Karta materiału',
  link: 'Karta odnośnika',
  embed: 'Osadzony element',
};

const lines = (...parts: (string | null | undefined)[]) => parts.filter(Boolean).join('\n');
const named = (name: string, value: string | null | undefined) => (value ? `${name}: ${value}` : '');
const spansText = (spans: readonly Span[]) => spans.map(({ text, link }) => (link ? `${text} [→ ${link.target}]` : text)).join('');
const pictureText = ({ media, alt, caption }: Picture) => lines(named('Plik', media), named('Tekst alternatywny', alt), named('Podpis', caption));

function itemsText(items: readonly ListItem[], ordered = false, start = 1, indent = ''): string {
  return items
    .map((item, at) =>
      lines(
        `${indent}${ordered ? `${start + at}.` : '•'} ${spansText(item.spans)}`,
        item.image && pictureText(item.image),
        item.items && itemsText(item.items, item.itemsOrdered, item.itemsStart, `${indent}   `),
      ),
    )
    .join('\n');
}

const blocksText = (blocks: readonly Block[]) => blocks.map(describe).join('\n');

/** What a block says, as plain text. */
function describe(block: Block): string {
  switch (block.type) {
    case 'heading':
      return `${block.text} (poziom ${block.level - 1})`;
    case 'paragraph':
      return spansText(block.spans);
    case 'list':
      return itemsText(block.items, block.ordered, block.start);
    case 'quote':
      return lines(spansText(block.spans), named('Autor', block.author), named('Źródło', block.source), named('Wygląd', block.variant));
    case 'image':
      return pictureText(block);
    case 'divider':
      return '———';
    case 'table':
      return [block.header, ...block.rows].map(row => row.map(spansText).join(' | ')).join('\n');
    case 'callout':
      return lines(named('Rodzaj', block.variant), block.title, blocksText(block.blocks));
    case 'steps':
      return lines(block.title, itemsText(block.items, true, block.start));
    case 'takeaways':
      return lines(block.title, itemsText(block.items));
    case 'checklist':
      return lines(block.title, ...block.items.map(item => `☐ ${spansText(item.spans)}`));
    case 'expandable':
      return lines(block.title, blocksText(block.blocks));
    case 'faq':
      return block.items.map(item => lines(item.question, blocksText(item.blocks))).join('\n');
    case 'gallery':
      return block.images.map(pictureText).join('\n');
    case 'video':
    case 'audio':
      return lines(named('Plik', block.media), block.title);
    case 'stat':
      return lines(block.value, block.label);
    case 'attachment':
      return lines(named('Plik', block.media), block.label);
    case 'content':
      return named('Materiał', block.code);
    case 'link':
      return lines(block.title, block.url, block.source);
    case 'embed':
      return `${block.kind}: ${block.code}`;
  }
}
