import type { DocNode } from './body';

export interface WrittenBody {
  markdown: string;
  /** The first line (from 1) of every top-level node of the document; null for a node that left no text. */
  lines: (number | null)[];
}

/** The extended markdown of the service for the document of the editor. */
export function writeMarkdown(doc: DocNode): WrittenBody {
  const parts: string[] = [];
  const lines: (number | null)[] = [];
  let next = 1;
  let previous: Previous = null;
  for (const node of doc.content ?? []) {
    const text = block(node, previous);
    if (!text) {
      lines.push(null);
      continue;
    }
    parts.push(text);
    lines.push(next);
    next += text.split('\n').length + 1;
    previous = after(node, previous);
  }
  return { markdown: parts.length ? parts.join('\n\n') + '\n' : '', lines };
}

// Two lists of one kind in a row would be read as one, so the second has the other marker.
type Previous = { type: string; alternate: boolean } | null;

const isAlternate = (node: DocNode, previous: Previous) => previous?.type === node.type && !previous.alternate;

const after = (node: DocNode, previous: Previous): Previous => ({ type: node.type, alternate: isAlternate(node, previous) });

function flow(nodes: DocNode[]): string {
  let previous: Previous = null;
  const parts: string[] = [];
  for (const node of nodes) {
    const text = block(node, previous);
    if (!text) continue;
    parts.push(text);
    previous = after(node, previous);
  }
  return parts.join('\n\n');
}

function block(node: DocNode, previous: Previous = null): string {
  const children = node.content ?? [];
  const attr = (name: string) => String(node.attrs?.[name] ?? '');
  switch (node.type) {
    case 'paragraph':
      return inline(children);
    case 'heading':
      return heading('#'.repeat(Number(node.attrs?.['level'])), node);
    case 'bulletList':
    case 'orderedList':
      return list(node, isAlternate(node, previous));
    case 'blockquote':
      return prefixed(flow(children), '> ', '>');
    case 'horizontalRule':
      return '---';
    case 'image':
      return image(attr('media'), attr('alt'), attr('caption'));
    case 'table':
      return table(node);
    case 'quote':
      return special('quote', node, ['author', 'source', 'variant'], flow(children));
    case 'callout':
      return special('callout', node, ['variant', 'title'], flow(children));
    case 'steps':
    case 'takeaways':
      return special(node.type, node, ['title'], flow(children));
    case 'expandable':
      return special('expandable', node, ['title'], flow(children));
    case 'checklist':
      return special('checklist', node, ['title'], children.map(checkItem).join('\n'));
    case 'faq':
      return special('faq', node, [], children.map(faqItem).filter(Boolean).join('\n\n'));
    case 'gallery':
      return special('gallery', node, [], (node.attrs?.['images'] as { media: string; alt: string; caption: string }[])
        .map(item => image(item.media, item.alt, item.caption)).join('\n'));
    case 'video':
    case 'audio':
      return special(node.type, node, ['media', 'title']);
    case 'stat':
      return special('stat', node, ['value', 'label']);
    case 'attachment':
      return special('attachment', node, ['media', 'label']);
    case 'content':
      return special('content', node, ['code']);
    case 'linkCard':
      return special('link', node, ['url', 'title', 'source']);
    case 'embed':
      return special('embed', node, ['kind', 'code']);
    default:
      throw new Error(`Brak zapisu elementu „${node.type}”.`);
  }
}

const BARE_FIELDS = new Set(['media', 'code', 'kind', 'variant']);

function special(name: string, node: DocNode, fields: string[], content = ''): string {
  const values = fields
    .map(field => [field, fieldValue(String(node.attrs?.[field] ?? ''))])
    .filter(([, value]) => value)
    .map(([field, value]) => (BARE_FIELDS.has(field) ? `${field}=${value}` : `${field}="${value}"`));
  const id = node.attrs?.['id'];
  const attributes = [...(id ? [`#${id}`] : []), ...values].join(' ');
  return `:::${name}${attributes ? `{${attributes}}` : ''}\n${content ? content + '\n' : ''}:::`;
}

/** A field has no escapes, so it can hold neither a straight quotation mark nor a new line. */
export const fieldValue = (value: string) => value.replace(/\s+/g, ' ').trim().replace(/"([^"]*)"/g, '„$1”').replaceAll('"', '”');

function heading(hashes: string, node: DocNode): string {
  const text = plain(node.content ?? []);
  const id = node.attrs?.['id'];
  return text && `${hashes} ${escapeText(text).replace(/(^|\s)(#+)/g, '$1\\$2')}${id ? ` {#${id}}` : ''}`;
}

const plain = (nodes: DocNode[]) => nodes.map(node => node.text ?? ' ').join('').replace(/\s+/g, ' ').trim();

function list(node: DocNode, alternate: boolean): string {
  const start = Number(node.attrs?.['start'] ?? 1);
  return (node.content ?? [])
    .map((item, index) => {
      const marker = node.type === 'orderedList' ? `${start + index}${alternate ? ')' : '.'} ` : alternate ? '* ' : '- ';
      const text = listItem(item);
      return (marker + prefixed(text, ' '.repeat(marker.length), '').trimStart()).trimEnd();
    })
    .join('\n');
}

function listItem(item: DocNode): string {
  let text = '';
  for (const child of item.content ?? []) {
    const part = block(child);
    if (!part) continue;
    // A list may stand right under its text, unless its numbers start elsewhere than at 1.
    const tight = child.type === 'bulletList' || (child.type === 'orderedList' && Number(child.attrs?.['start'] ?? 1) === 1);
    text += (text ? (tight ? '\n' : '\n\n') : '') + part;
  }
  return text;
}

function checkItem(item: DocNode): string {
  const id = item.attrs?.['id'];
  const text = inline(item.content ?? []);
  return `- [ ] ${prefixed(text, '  ', '').trimStart()}${id ? ` {#${id}}` : ''}`;
}

function faqItem(item: DocNode): string {
  const [question, ...answer] = item.content ?? [];
  return [question ? heading('###', question) : '', flow(answer)].filter(Boolean).join('\n');
}

function table(node: DocNode): string {
  const rows = (node.content ?? []).map(row =>
    (row.content ?? []).map(cell => inline((cell.content ?? []).flatMap(paragraph => paragraph.content ?? []).map(withoutBreaks))),
  );
  const line = (cells: string[]) => `| ${cells.join(' | ')} |`;
  const [header, ...body] = rows;
  return [line(header), line(header.map(() => '---')), ...body.map(line)].join('\n');
}

const withoutBreaks = (node: DocNode): DocNode => (node.type === 'hardBreak' ? { type: 'text', text: ' ' } : node);

const image = (media: string, alt: string, caption: string) =>
  `![${escapeText(oneLine(alt))}](media:${media}${caption.trim() ? ` "${oneLine(caption).replace(/[\\"&<]/g, '\\$&')}"` : ''})`;

const oneLine = (text: string) => text.replace(/\s+/g, ' ').trim();

const prefixed = (text: string, prefix: string, empty: string) =>
  text.split('\n').map(line => (line ? prefix + line : empty)).join('\n');

interface Run {
  text: string;
  bold: boolean;
  italic: boolean;
  link: string;
}

const PUNCTUATION = /[\p{P}\p{S}]/u;

/** Text with its formatting; a hard break is a backslash at the end of a line. */
function inline(nodes: DocNode[]): string {
  const lines: Run[][] = [[]];
  for (const node of nodes) {
    if (node.type === 'hardBreak') {
      lines.push([]);
      continue;
    }
    const mark = (type: string) => node.marks?.find(candidate => candidate.type === type);
    const link = mark('link');
    const run = {
      text: (node.text ?? '').replace(/\s/g, ' '),
      bold: !!mark('bold'),
      italic: !!mark('italic'),
      link: link ? linkTarget(String(link.attrs?.['kind']), String(link.attrs?.['target'])) : '',
    };
    if (run.text) lines[lines.length - 1].push(run);
  }
  // Breaks before the first and after the last text mean nothing, and an empty line would end the paragraph.
  return lines
    .map(line => escapeLineStart(links(trimRuns(line))))
    .filter(Boolean)
    .join('\\\n');
}

function linkTarget(kind: string, target: string): string {
  if (kind === 'place') return `#${target}`;
  return kind === 'url' ? target.trim().replace(/\s/g, '%20').replace(/[\\()&<>*_]/g, '\\$&') : `${kind}:${target}`;
}

function trimRuns(runs: Run[]): Run[] {
  const trimmed = runs.map(run => ({ ...run }));
  while (trimmed.length && !trimmed[0].text.trimStart()) trimmed.shift();
  while (trimmed.length && !trimmed[trimmed.length - 1].text.trimEnd()) trimmed.pop();
  if (trimmed.length) {
    trimmed[0].text = trimmed[0].text.trimStart();
    const last = trimmed[trimmed.length - 1];
    last.text = last.text.trimEnd();
  }
  return trimmed;
}

function links(runs: Run[]): string {
  return groups(runs, 'link')
    .map(({ key, runs: inside }, index, all) => {
      const before = index ? lastChar(all[index - 1].runs) : '';
      const behind = index < all.length - 1 ? firstChar(all[index + 1].runs) : '';
      // Inside a link the brackets are the neighbours of the text.
      return key ? `[${emphasis(inside, '[', ']')}](${key})` : emphasis(inside, index ? ')' : before, behind && '[');
    })
    .join('');
}

const firstChar = (runs: Run[]) => runs[0]?.text[0] ?? '';
const lastChar = (runs: Run[]) => runs[runs.length - 1]?.text.slice(-1) ?? '';

function groups<K extends keyof Run>(runs: Run[], by: K): { key: Run[K]; runs: Run[] }[] {
  const result: { key: Run[K]; runs: Run[] }[] = [];
  for (const run of runs) {
    const last = result[result.length - 1];
    if (last && last.key === run[by]) last.runs.push(run);
    else result.push({ key: run[by], runs: [run] });
  }
  return result;
}

function emphasis(runs: Run[], before: string, behind: string): string {
  const tidy = loosen(loosen(runs, 'bold', before, behind), 'italic', before, behind);
  return groups(tidy, 'bold')
    .map(({ key: bold, runs: inside }) => {
      const text = groups(inside, 'italic')
        .map(({ key: italic, runs: rest }) => {
          const plainText = rest.map(run => escapeText(run.text)).join('');
          return italic ? `*${plainText}*` : plainText;
        })
        .join('');
      return bold ? `**${text}**` : text;
    })
    .join('');
}

/**
 * A marker next to a space, or between a letter outside and a punctuation mark inside, is read as plain asterisks. Such an
 * edge character is moved out of the formatting: the text stays the same and only the edge loses its weight.
 */
function loosen(runs: Run[], style: 'bold' | 'italic', before: string, behind: string): Run[] {
  const characters = runs.flatMap(run => [...run.text].map(text => ({ ...run, text })));
  let changed = true;
  while (changed) {
    changed = false;
    characters.forEach((character, index) => {
      if (!character[style]) return;
      const previous = characters[index - 1];
      const next = characters[index + 1];
      // The bold text is written around the italic one, so italics also end where the weight changes.
      const ends = (neighbour: Run | undefined) => !neighbour?.[style] || neighbour.bold !== character.bold;
      const opens = ends(previous) && edgeFails(character.text, previous?.text ?? before);
      const closes = ends(next) && edgeFails(character.text, next?.text ?? behind);
      if (opens || closes) {
        character[style] = false;
        changed = true;
      }
    });
  }
  return characters;
}

const edgeFails = (inside: string, outside: string) =>
  inside === ' ' || (PUNCTUATION.test(inside) && !!outside && outside !== ' ' && !PUNCTUATION.test(outside));

/** The last `!` too: before a link it would make a picture of it. */
const escapeText = (text: string) => text.replace(/[\\`*_[\]<&~|]|!$/g, '\\$&');

/** Marks that would make a block of a line: headings, quotes, lists, fences, underlines of a heading. */
const escapeLineStart = (line: string) => line.replace(/^([#>+\-=:])/, '\\$1').replace(/^(\d{1,9})([.)])(?=\s|$)/, '$1\\$2');
