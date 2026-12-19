import type { Block, Body, DocNode, ListItem, Span } from './body';

const KNOWN_SCHEMA = 1;

export class UnknownBodyError extends Error {}

/** The document of the editor for a stored body. An element the panel does not know stops the reading: saving would lose it. */
export function readBody(bodyJson: string): DocNode {
  const body = JSON.parse(bodyJson) as Body;
  if (body.schemaVersion !== KNOWN_SCHEMA) throw new UnknownBodyError(`Treść ma nieznaną wersję formatu (${body.schemaVersion}).`);
  const content = body.blocks.map(blockNode);
  return { type: 'doc', content: content.length ? content : [{ type: 'paragraph' }] };
}

function blockNode(block: Block): DocNode {
  const id = block.id ?? null;
  switch (block.type) {
    case 'heading':
      return { type: 'heading', attrs: { id, level: block.level }, content: textNodes(block.text) };
    case 'paragraph':
      return { type: 'paragraph', content: inline(block.spans) };
    case 'list':
      return list(block.ordered, block.start, block.items);
    case 'quote':
      return id === null
        ? { type: 'blockquote', content: paragraphs(block.spans) }
        : {
            type: 'quote',
            attrs: { id, author: block.author ?? '', source: block.source ?? '', variant: block.variant ?? '' },
            content: paragraphs(block.spans),
          };
    case 'image':
      return { type: 'image', attrs: { media: block.media, alt: block.alt, caption: block.caption ?? '' } };
    case 'divider':
      return { type: 'horizontalRule' };
    case 'table':
      return {
        type: 'table',
        content: [
          { type: 'tableRow', content: block.header.map(cell => ({ type: 'tableHeader', content: [cellParagraph(cell)] })) },
          ...block.rows.map(row => ({ type: 'tableRow', content: row.map(cell => ({ type: 'tableCell', content: [cellParagraph(cell)] })) })),
        ],
      };
    case 'callout':
      return { type: 'callout', attrs: { id, variant: block.variant, title: block.title ?? '' }, content: flow(block.blocks) };
    case 'steps':
      return { type: 'steps', attrs: { id, title: block.title ?? '' }, content: [list(true, block.start, block.items)] };
    case 'takeaways':
      return { type: 'takeaways', attrs: { id, title: block.title ?? '' }, content: [list(false, undefined, block.items)] };
    case 'checklist':
      return {
        type: 'checklist',
        attrs: { id, title: block.title ?? '' },
        content: block.items.map(item => ({ type: 'checkItem', attrs: { id: item.id }, content: inline(item.spans) })),
      };
    case 'expandable':
      return { type: 'expandable', attrs: { id, title: block.title }, content: flow(block.blocks) };
    case 'faq':
      return {
        type: 'faq',
        attrs: { id },
        content: block.items.map(item => ({
          type: 'faqItem',
          content: [{ type: 'faqQuestion', attrs: { id: item.id }, content: textNodes(item.question) }, ...flow(item.blocks)],
        })),
      };
    case 'gallery':
      return {
        type: 'gallery',
        attrs: { id, images: block.images.map(image => ({ media: image.media, alt: image.alt, caption: image.caption ?? '' })) },
      };
    case 'video':
    case 'audio':
      return { type: block.type, attrs: { id, media: block.media, title: block.title ?? '' } };
    case 'stat':
      return { type: 'stat', attrs: { id, value: block.value, label: block.label } };
    case 'attachment':
      return { type: 'attachment', attrs: { id, media: block.media, label: block.label } };
    case 'content':
      return { type: 'content', attrs: { id, code: block.code } };
    case 'link':
      return { type: 'linkCard', attrs: { id, url: block.url, title: block.title, source: block.source ?? '' } };
    case 'embed':
      return { type: 'embed', attrs: { id, kind: block.kind, code: block.code } };
    default:
      throw new UnknownBodyError(`Treść ma element, którego ten panel nie zna („${(block as { type: string }).type}”).`);
  }
}

const flow = (blocks: Block[]): DocNode[] => (blocks.length ? blocks.map(blockNode) : [{ type: 'paragraph' }]);

function list(ordered: boolean, start: number | undefined, items: ListItem[]): DocNode {
  const content = items.map(item => {
    const nodes = paragraphs(item.spans);
    if (item.image) nodes.push({ type: 'image', attrs: { media: item.image.media, alt: item.image.alt, caption: item.image.caption ?? '' } });
    if (item.items?.length) nodes.push(list(item.itemsOrdered ?? false, item.itemsStart, item.items));
    return { type: 'listItem', content: nodes };
  });
  return ordered ? { type: 'orderedList', attrs: { start: start ?? 1 }, content } : { type: 'bulletList', content };
}

/** Paragraphs of a quote or a list item arrive joined by an empty line. */
function paragraphs(spans: Span[]): DocNode[] {
  const parts: Span[][] = [[]];
  for (const span of spans) {
    span.text.split('\n\n').forEach((text, index) => {
      if (index > 0) parts.push([]);
      if (text) parts[parts.length - 1].push({ ...span, text });
    });
  }
  return parts.map(part => ({ type: 'paragraph', content: inline(part) }));
}

const cellParagraph = (spans: Span[]): DocNode => ({ type: 'paragraph', content: inline(spans) });

const textNodes = (text: string): DocNode[] => (text ? [{ type: 'text', text }] : []);

function inline(spans: Span[]): DocNode[] {
  return spans.flatMap(span => {
    const marks: NonNullable<DocNode['marks']> = [];
    if (span.link) marks.push({ type: 'link', attrs: { kind: span.link.kind, target: span.link.target } });
    if (span.bold) marks.push({ type: 'bold' });
    if (span.italic) marks.push({ type: 'italic' });
    return span.text.split('\n').flatMap((text, index) => [
      ...(index > 0 ? [{ type: 'hardBreak' }] : []),
      ...(text ? [{ type: 'text', text, ...(marks.length ? { marks } : {}) }] : []),
    ]);
  });
}
