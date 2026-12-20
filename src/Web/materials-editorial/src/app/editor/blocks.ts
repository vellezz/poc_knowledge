import type { Editor, JSONContent } from '@tiptap/core';
import type { Node as DocumentNode } from '@tiptap/pm/model';
import { NodeSelection, TextSelection } from '@tiptap/pm/state';

/** A block of the document itself, not one inside another. */
export interface BlockAt {
  index: number;
  pos: number;
  node: DocumentNode;
}

export interface Place {
  id: string;
  label: string;
}

/** The block with the cursor. */
export function currentBlock(editor: Editor): BlockAt | null {
  const { doc, selection } = editor.state;
  return blockAt(doc, selection.$from.index(0));
}

export function blockAt(doc: DocumentNode, index: number): BlockAt | null {
  if (index < 0 || index >= doc.childCount) return null;
  let pos = 0;
  for (let at = 0; at < index; at++) pos += doc.child(at).nodeSize;
  return { index, pos, node: doc.child(index) };
}

/** Puts a block one place higher or lower and keeps the cursor in it. */
export function moveBlock(editor: Editor, block: BlockAt, step: -1 | 1): void {
  const { doc, selection, tr } = editor.state;
  const other = blockAt(doc, block.index + step);
  if (!other) return;
  const end = block.pos + block.node.nodeSize;
  const target = step < 0 ? other.pos : block.pos + other.node.nodeSize;
  tr.delete(block.pos, end).insert(target, block.node);
  const moved = target - block.pos;
  if (selection.from >= block.pos && selection.to <= end) {
    tr.setSelection(
      selection instanceof NodeSelection
        ? NodeSelection.create(tr.doc, selection.from + moved)
        : TextSelection.create(tr.doc, selection.anchor + moved, selection.head + moved),
    );
  }
  editor.view.dispatch(tr);
  reveal(editor, target);
  editor.view.focus();
}

export function duplicateBlock(editor: Editor, block: BlockAt): void {
  const after = block.pos + block.node.nodeSize;
  editor.chain().insertContentAt(after, withoutIds(block.node.toJSON() as JSONContent)).run();
  select(editor, after);
}

export function removeBlock(editor: Editor, block: BlockAt): void {
  const range = { from: block.pos, to: block.pos + block.node.nodeSize };
  if (editor.state.doc.childCount === 1) editor.chain().insertContentAt(range, { type: 'paragraph' }).focus(1).run();
  else editor.chain().deleteRange(range).focus().run();
}

/** An empty paragraph under a block, with the cursor in it; an empty one that is already there will do. */
export function paragraphUnder(editor: Editor, block: BlockAt): void {
  const after = block.pos + block.node.nodeSize;
  editor.chain().insertContentAt(after, { type: 'paragraph' }).focus(after + 1).run();
}

const TEXT_BLOCKS = ['paragraph', 'heading', 'bulletList', 'orderedList', 'blockquote'];

export const isText = (node: DocumentNode) => TEXT_BLOCKS.includes(node.type.name);

export type TextKind = 'paragraph' | 'heading' | 'bulletList' | 'orderedList' | 'quote' | 'callout';

/** Makes another kind of block of a text one; the text stays. */
export function convertBlock(editor: Editor, block: BlockAt, kind: TextKind, level = 2): void {
  const lines = linesOf(block.node.toJSON() as JSONContent);
  const paragraphs = lines.map(content => ({ type: 'paragraph', content }));
  const id = block.node.type.name === 'heading' ? block.node.attrs['id'] : null;
  const content: JSONContent[] =
    kind === 'paragraph'
      ? paragraphs
      : kind === 'heading'
        ? lines.map((line, index) => ({ type: 'heading', attrs: { level, id: index ? null : id }, content: plain(line) }))
        : kind === 'bulletList' || kind === 'orderedList'
          ? [{ type: kind, content: paragraphs.map(paragraph => ({ type: 'listItem', content: [paragraph] })) }]
          : [{ type: kind, attrs: kind === 'callout' ? { variant: 'tip' } : {}, content: paragraphs }];
  editor.chain().insertContentAt({ from: block.pos, to: block.pos + block.node.nodeSize }, content).run();
  const made = editor.state.doc.nodeAt(block.pos);
  if (made) editor.chain().focus(TextSelection.near(editor.state.doc.resolve(block.pos + made.nodeSize - 1), -1).from).run();
}

/** The text of a block, a paragraph or an item of a list at a time. */
function linesOf(node: JSONContent): JSONContent[][] {
  if (node.type === 'paragraph' || node.type === 'heading') return [node.content ?? []];
  return (node.content ?? []).flatMap(linesOf);
}

/** A heading takes plain text only. */
function plain(content: JSONContent[]): JSONContent[] {
  const text = content.map(node => node.text ?? ' ').join('');
  return text ? [{ type: 'text', text }] : [];
}

const withoutIds = (node: JSONContent): JSONContent => ({
  ...node,
  ...(node.attrs ? { attrs: { ...node.attrs, ...('id' in node.attrs ? { id: null } : {}) } } : {}),
  ...(node.content ? { content: node.content.map(withoutIds) } : {}),
});

/** Selects an element, or puts the cursor in a text. */
export function select(editor: Editor, pos: number): void {
  const node = editor.state.doc.nodeAt(pos);
  if (!node) return;
  if (node.isAtom) editor.chain().setNodeSelection(pos).focus().run();
  else editor.chain().focus(pos + 1).run();
  reveal(editor, pos);
}

export function reveal(editor: Editor, pos: number, block: ScrollLogicalPosition = 'nearest'): void {
  (editor.view.nodeDOM(pos) as HTMLElement | null)?.scrollIntoView?.({ block });
}

const LETTERS = 'abcdefghijklmnopqrstuvwxyz0123456789';

/** An identifier of an element; the service accepts letters, digits and hyphens. */
export const newPlaceId = () => 'n' + Array.from(crypto.getRandomValues(new Uint8Array(9)), byte => LETTERS[byte % LETTERS.length]).join('');

/** Ids given by the service or by this panel; a name written by a person is everything else. */
const GIVEN = /^([hbi]\d+|n[a-z0-9]{9})$/;

export const placeName = (id: unknown) => (typeof id === 'string' && id && !GIVEN.test(id) ? id : '');

/** Where a link inside the text can lead: every heading, and every other element that was given a name. */
export function placesOf(doc: DocumentNode): Place[] {
  const places: Place[] = [];
  doc.descendants(node => {
    const id = node.attrs['id'] as string | null | undefined;
    if (!id) return;
    if (node.type.name === 'heading') places.push({ id, label: node.textContent || 'Nagłówek bez tekstu' });
    else if (placeName(id)) places.push({ id, label: `# ${id}` });
  });
  return places;
}

export function positionOf(doc: DocumentNode, id: string): number | null {
  let found: number | null = null;
  doc.descendants((node, pos) => {
    if (found === null && String(node.attrs['id'] ?? '').toLowerCase() === id.toLowerCase()) found = pos;
    return found === null;
  });
  return found;
}

/** Links to places that are no longer in the text; the service would not take them. */
export function brokenLinks(doc: DocumentNode): number[] {
  const broken: number[] = [];
  doc.descendants((node, pos) => {
    const link = node.marks.find(mark => mark.type.name === 'link' && mark.attrs['kind'] === 'place');
    if (link && positionOf(doc, link.attrs['target']) === null) broken.push(pos);
  });
  return broken;
}

/** Letters, digits and hyphens, as the service wants an id to be. */
export const slug = (text: string) =>
  text.toLowerCase().replace(/ł/g, 'l').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-z0-9]+/g, '-').slice(0, 40).replace(/^-|-$/g, '');

/** The name a place can have: not taken by another one, and not like an id given by a program. */
export function freeName(doc: DocumentNode, wanted: string, own: string): string {
  const base = slug(wanted) || 'miejsce';
  let name = base;
  for (let number = 2; GIVEN.test(name) || (name !== own && positionOf(doc, name) !== null); number++) name = `${base}-${number}`;
  return name;
}

/** Gives a place another id and leads its links there. */
export function renamePlace(editor: Editor, block: BlockAt, id: string): void {
  const { doc, schema, tr } = editor.state;
  const old = String(block.node.attrs['id'] ?? '');
  tr.setNodeAttribute(block.pos, 'id', id);
  doc.descendants((node, pos) => {
    const link = node.marks.find(mark => mark.type.name === 'link' && mark.attrs['kind'] === 'place' && mark.attrs['target'] === old);
    if (link) tr.addMark(pos, pos + node.nodeSize, schema.marks['link'].create({ kind: 'place', target: id }));
  });
  editor.view.dispatch(tr);
}
