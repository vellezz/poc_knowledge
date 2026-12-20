/** The body of a version as the service returns it (`bodyJson`, schema version 1). */
export interface Body {
  schemaVersion: number;
  blocks: Block[];
}

export interface Span {
  text: string;
  bold?: boolean;
  italic?: boolean;
  link?: { kind: LinkKind; target: string };
}

export type LinkKind = 'url' | 'content' | 'cite' | 'term' | 'place';

export interface Picture {
  media: string;
  alt: string;
  caption?: string | null;
}

export interface ListItem {
  spans: Span[];
  items?: ListItem[];
  itemsOrdered?: boolean;
  itemsStart?: number;
  image?: Picture;
}

export type Block = { id?: string } & (
  | { type: 'heading'; level: number; text: string }
  | { type: 'paragraph'; spans: Span[] }
  | { type: 'list'; ordered: boolean; start?: number; items: ListItem[] }
  | { type: 'quote'; spans: Span[]; author?: string; source?: string; variant?: string }
  | ({ type: 'image' } & Picture)
  | { type: 'divider' }
  | { type: 'table'; header: Span[][]; rows: Span[][][] }
  | { type: 'callout'; variant: string; title?: string; blocks: Block[] }
  | { type: 'steps'; title?: string; start?: number; items: ListItem[] }
  | { type: 'takeaways'; title?: string; items: ListItem[] }
  | { type: 'checklist'; title?: string; items: { id: string; spans: Span[] }[] }
  | { type: 'expandable'; title: string; blocks: Block[] }
  | { type: 'faq'; items: { id: string; question: string; blocks: Block[] }[] }
  | { type: 'gallery'; images: Picture[] }
  | { type: 'video'; media: string; title?: string }
  | { type: 'audio'; media: string; title?: string }
  | { type: 'stat'; value: string; label: string }
  | { type: 'attachment'; media: string; label: string }
  | { type: 'content'; code: string }
  | { type: 'link'; url: string; title: string; source?: string }
  | { type: 'embed'; kind: string; code: string }
);

/** A node of the editor's document (the JSON of ProseMirror). */
export interface DocNode {
  type: string;
  attrs?: Record<string, unknown>;
  content?: DocNode[];
  marks?: { type: string; attrs?: Record<string, unknown> }[];
  text?: string;
}
