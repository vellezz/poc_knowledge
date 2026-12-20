import { type Editor, Extension, type Extensions, Mark, mergeAttributes, Node } from '@tiptap/core';
import { Blockquote } from '@tiptap/extension-blockquote';
import { Bold } from '@tiptap/extension-bold';
import { Document } from '@tiptap/extension-document';
import { HardBreak } from '@tiptap/extension-hard-break';
import { Heading } from '@tiptap/extension-heading';
import { HorizontalRule } from '@tiptap/extension-horizontal-rule';
import { Italic } from '@tiptap/extension-italic';
import { BulletList, ListItem, ListKeymap, OrderedList } from '@tiptap/extension-list';
import { Paragraph } from '@tiptap/extension-paragraph';
import { Table, TableCell, TableHeader, TableRow } from '@tiptap/extension-table';
import { Text } from '@tiptap/extension-text';
import { UniqueID } from '@tiptap/extension-unique-id';
import { Dropcursor, Gapcursor, Placeholder, TrailingNode, UndoRedo } from '@tiptap/extensions';
import type { Node as DocumentNode } from '@tiptap/pm/model';
import { NodeSelection, Plugin } from '@tiptap/pm/state';
import { Decoration, DecorationSet } from '@tiptap/pm/view';
import { search } from 'prosemirror-search';
import { EMBED_KINDS, nameOf } from '../labels';
import type { ResolvedMedia } from '../../features/media/media-previews';
import { newPlaceId, placeName } from './blocks';

export interface EditorNeeds {
  preview(code: string, kind: string): Promise<ResolvedMedia | null>;
  contentTitle(id: string): Promise<string>;
}

export interface GalleryImage {
  media: string;
  alt: string;
  caption: string;
}

/** Attributes kept in the HTML, so that copying inside the editor does not lose them. */
const attributes = (names: string[]) =>
  Object.fromEntries(
    names.map(name => [
      name,
      {
        default: '',
        // Null leaves what the rule of the element found, or else the default.
        parseHTML: (element: HTMLElement) => element.getAttribute(`data-${name}`),
        renderHTML: (values: Record<string, unknown>) => ({ [`data-${name}`]: values[name] }),
      },
    ]),
  );

/** An element with text inside. */
const frame = (name: string, content: string, names: string[], group = 'special') =>
  Node.create({
    name,
    group,
    content,
    defining: true,
    addAttributes: () => attributes(names),
    parseHTML: () => [{ tag: `div[data-el="${name}"]` }],
    renderHTML: ({ HTMLAttributes }) => ['div', mergeAttributes(HTMLAttributes, { 'data-el': name }), 0],
  });

type Render = (node: DocumentNode, body: HTMLElement) => void;

/** An element without text: the page shows what it is, its settings are in the side panel. */
const card = (name: string, names: string[], render: Render, group = 'special') =>
  Node.create({
    name,
    group,
    atom: true,
    draggable: true,
    addAttributes: () => attributes(names),
    parseHTML: () => [{ tag: `div[data-el="${name}"]` }],
    renderHTML: ({ HTMLAttributes }) => ['div', mergeAttributes(HTMLAttributes, { 'data-el': name })],
    addNodeView:
      () =>
      ({ node: first }) => {
        let shown = first;
        const dom = document.createElement('div');
        dom.dataset['el'] = name;
        render(shown, dom);
        return {
          dom,
          ignoreMutation: () => true,
          update(next) {
            if (next.type.name !== name) return false;
            if (next.attrs !== shown.attrs) {
              dom.replaceChildren();
              render(next, dom);
            }
            shown = next;
            return true;
          },
        };
      },
  });

function part(tag: string, className: string, text = ''): HTMLElement {
  const created = document.createElement(tag);
  created.className = className;
  created.textContent = text;
  return created;
}

const PLAYER_NAMES: Record<string, string> = { image: 'Obraz', video: 'Wideo', audio: 'Audio' };

function player(needs: EditorNeeds, kind: string, code: string, alt = ''): HTMLElement {
  const name = PLAYER_NAMES[kind];
  const box = part('div', `preview ${kind}`, code ? `${name}: wczytywanie…` : `${name}: wybierz plik`);
  if (!code) return box;
  needs.preview(code, kind).then(
    media => {
      if (!media) {
        box.textContent = `${name}: pliku nie ma albo nie jest jeszcze gotowy`;
        return;
      }
      if (kind === 'image') {
        const image = document.createElement('img');
        image.src = media.url;
        image.alt = alt;
        box.replaceChildren(image);
        return;
      }
      const view = document.createElement(kind as 'video' | 'audio');
      view.src = media.url;
      view.controls = true;
      view.preload = 'metadata';
      box.replaceChildren(view);
    },
    () => {
      box.textContent = `${name}: nie udało się wczytać podglądu`;
    },
  );
  return box;
}

const Link = Mark.create({
  name: 'link',
  inclusive: false,
  addAttributes: () => attributes(['kind', 'target']),
  parseHTML: () => [
    { tag: 'a[data-kind][data-target]' },
    { tag: 'a[href^="https:"]', getAttrs: (node: HTMLElement) => ({ kind: 'url', target: node.getAttribute('href') }) },
  ],
  renderHTML: ({ HTMLAttributes }) => ['a', HTMLAttributes, 0],
});

/** Shows the name of a place next to it, and marks what a search found. */
const Places = Extension.create({
  name: 'places',
  addProseMirrorPlugins: () => [
    new Plugin({
      props: {
        decorations({ doc }) {
          const names: Decoration[] = [];
          doc.forEach((node, pos) => {
            const name = placeName(node.attrs['id']);
            if (name) names.push(Decoration.node(pos, pos + node.nodeSize, { 'data-place': name }));
          });
          return DecorationSet.create(doc, names);
        },
      },
    }),
    search(),
  ],
});

const CheckItem = frame('checkItem', 'inline*', [], '').extend({
  addKeyboardShortcuts() {
    return {
      // Enter in the empty last item leaves the list, as in every other list.
      Enter: ({ editor }) => {
        const { $from, empty } = editor.state.selection;
        if (!empty || $from.parent.type.name !== this.name || $from.parent.content.size) return false;
        const list = $from.node(-1);
        if ($from.index(-1) !== list.childCount - 1 || list.childCount === 1) return false;
        const item = { from: $from.before(), to: $from.after() };
        const after = $from.after(-1);
        return editor
          .chain()
          .insertContentAt(after, { type: 'paragraph' })
          .deleteRange(item)
          .focus(after - (item.to - item.from) + 1)
          .run();
      },
    };
  },
});

const WITH_ID = [
  'heading', 'quote', 'callout', 'steps', 'takeaways', 'checklist', 'checkItem', 'expandable', 'faq', 'faqQuestion',
  'gallery', 'video', 'audio', 'stat', 'attachment', 'content', 'linkCard', 'embed',
];

const LIST = '(bulletList | orderedList)';

export function extensions(needs: EditorNeeds): Extensions {
  return [
    Document.extend({ content: '(block | special)+' }),
    Text,
    Paragraph,
    HardBreak,
    Bold,
    Italic,
    Link,
    // The keys are those of the styles on the toolbar; the editor handles them itself.
    Heading.configure({ levels: [2, 3, 4, 5] }).extend({ content: 'text*', marks: '', addKeyboardShortcuts: () => ({}) }),
    BulletList,
    OrderedList,
    ListItem.extend({ content: `paragraph+ image? ${LIST}?` }),
    ListKeymap,
    Blockquote.extend({ content: 'paragraph+' }),
    HorizontalRule,
    Table,
    TableRow,
    TableHeader.extend({ content: 'paragraph' }),
    TableCell.extend({ content: 'paragraph' }),

    frame('quote', 'paragraph+', ['author', 'source', 'variant']),
    frame('callout', `(paragraph | ${LIST})+`, ['variant', 'title']),
    frame('steps', 'orderedList', ['title']),
    frame('takeaways', 'bulletList', ['title']),
    frame('checklist', 'checkItem+', ['title']),
    CheckItem,
    frame('expandable', 'block+', ['title']),
    frame('faq', 'faqItem+', []),
    frame('faqItem', `faqQuestion (paragraph | ${LIST})+`, [], ''),
    frame('faqQuestion', 'text*', [], '').extend({ marks: '' }),

    card(
      'image',
      ['media', 'alt', 'caption'],
      (node, body) => {
        body.append(player(needs, 'image', node.attrs['media'], node.attrs['alt']), part('div', 'caption', node.attrs['caption']));
        if (!node.attrs['alt']) body.append(part('div', 'lacks', 'Napisz, co widać na obrazie'));
      },
      'block',
    ),
    card('gallery', [], (node, body) => {
      const images = node.attrs['images'] as GalleryImage[];
      const grid = part('div', 'gallery');
      grid.append(...images.map(image => player(needs, 'image', image.media, image.alt)));
      body.append(part('div', 'kind', `Galeria, obrazów: ${images.length}`), grid);
      if (images.length < 2) body.append(part('div', 'lacks', 'Galeria musi mieć od 2 do 10 obrazów'));
      if (images.some(image => !image.alt)) body.append(part('div', 'lacks', 'Napisz, co widać na obrazie'));
    }).extend({
      addAttributes: () => ({
        images: {
          default: [],
          parseHTML: (dom: HTMLElement) => JSON.parse(dom.getAttribute('data-images') ?? '[]') as GalleryImage[],
          renderHTML: (values: Record<string, unknown>) => ({ 'data-images': JSON.stringify(values['images']) }),
        },
      }),
    }),
    ...['video', 'audio'].map(kind =>
      card(kind, ['media', 'title'], (node, body) => {
        body.append(player(needs, kind, node.attrs['media']), part('div', 'caption', node.attrs['title']));
      }),
    ),
    card('stat', ['value', 'label'], (node, body) => {
      body.append(part('div', 'value', node.attrs['value'] || '—'), part('div', 'caption', node.attrs['label'] || 'Wpisz opis liczby'));
    }),
    card('attachment', ['media', 'label'], (node, body) => {
      body.append(part('span', 'kind', 'Plik'), part('strong', '', node.attrs['label'] || 'Załącznik bez etykiety'));
    }),
    card('content', ['code'], (node, body) => {
      const code = node.attrs['code'] as string;
      const title = part('strong', '', code ? 'wczytywanie…' : 'Wybierz materiał');
      body.append(part('span', 'kind', 'Czytaj'), title);
      if (code) needs.contentTitle(code).then(text => (title.textContent = text), () => (title.textContent = code));
    }),
    card('linkCard', ['url', 'title', 'source'], (node, body) => {
      const { url, title, source } = node.attrs;
      body.append(part('span', 'kind', 'Link'), part('strong', '', title || 'Link bez tytułu'), part('span', 'caption', source || url));
    }),
    card('embed', ['kind', 'code'], (node, body) => {
      const { kind, code } = node.attrs;
      body.append(part('span', 'kind', nameOf(EMBED_KINDS, kind)), part('strong', '', code || 'Wpisz kod'));
    }),

    Places,
    UniqueID.configure({ types: WITH_ID, generateID: newPlaceId }),
    UndoRedo,
    Dropcursor.configure({ color: '#2f5bea', width: 4 }),
    Gapcursor,
    TrailingNode,
    Placeholder.configure({ placeholder: 'Pisz tutaj. Wpisz / , aby dodać obraz, ramkę albo listę.' }),
  ];
}

export interface ElementAt {
  name: string;
  pos: number;
  node: DocumentNode;
}

export const ELEMENT_NAMES: Record<string, string> = {
  image: 'Obraz',
  gallery: 'Galeria',
  video: 'Wideo',
  audio: 'Audio',
  attachment: 'Załącznik',
  callout: 'Ramka',
  quote: 'Cytat',
  stat: 'Liczba',
  steps: 'Kroki',
  takeaways: 'Wnioski',
  checklist: 'Lista do odhaczania',
  expandable: 'Rozwijany fragment',
  faq: 'Pytania i odpowiedzi',
  content: 'Inny materiał',
  linkCard: 'Karta linku',
  embed: 'Quiz, ćwiczenie, test',
  table: 'Tabela',
  horizontalRule: 'Linia',
};

/** The element that is selected or holds the cursor; the innermost one. */
export function elementAt(editor: Editor): ElementAt | null {
  const { selection } = editor.state;
  if (selection instanceof NodeSelection && ELEMENT_NAMES[selection.node.type.name])
    return { name: selection.node.type.name, pos: selection.from, node: selection.node };
  const { $from } = selection;
  for (let depth = $from.depth; depth > 0; depth--) {
    const node = $from.node(depth);
    if (ELEMENT_NAMES[node.type.name]) return { name: node.type.name, pos: $from.before(depth), node };
  }
  return null;
}
