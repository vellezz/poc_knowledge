import type { DocNode } from './body';
import { readBody, UnknownBodyError } from './read-body';
import { SAMPLE_JSON, SAMPLE_MARKDOWN } from './sample.fixture';
import { writeMarkdown } from './write-markdown';

const write = (...content: DocNode[]) => writeMarkdown({ type: 'doc', content }).markdown.trimEnd();
const text = (value: string, ...marks: string[]): DocNode => ({ type: 'text', text: value, marks: marks.map(type => ({ type })) });
const p = (...content: DocNode[]): DocNode => ({ type: 'paragraph', content });
const item = (...content: DocNode[]): DocNode => ({ type: 'listItem', content });

describe('body of a material', () => {
  it('writes the sample of the specification back as it was', () => {
    expect(writeMarkdown(readBody(SAMPLE_JSON)).markdown).toBe(SAMPLE_MARKDOWN.replaceAll('    - ', '  - ')); // the indent of a nested list is free
  });

  it('knows the first line of every element', () => {
    const { markdown, lines } = writeMarkdown(readBody(SAMPLE_JSON));
    const rows = markdown.split('\n');
    expect(lines.map(line => rows[line! - 1][0])).not.toContain(undefined);
    expect(rows[lines[0]! - 1]).toBe('## Dlaczego sen jest ważny {#s1}');
  });

  it('refuses a body it does not fully know, because saving would lose a part of it', () => {
    expect(() => readBody('{"schemaVersion":1,"blocks":[{"type":"hologram"}]}')).toThrow(UnknownBodyError);
    expect(() => readBody('{"schemaVersion":2,"blocks":[]}')).toThrow(UnknownBodyError);
  });

  it('reads an empty body as one empty paragraph and writes it as nothing', () => {
    const doc = readBody('{"schemaVersion":1,"blocks":[]}');
    expect(doc.content).toEqual([{ type: 'paragraph' }]);
    expect(writeMarkdown(doc)).toEqual({ markdown: '', lines: [null] });
  });

  it.each([
    ['# nie nagłówek', '\\# nie nagłówek'],
    ['- nie lista', '\\- nie lista'],
    ['1. nie lista', '1\\. nie lista'],
    ['::: nie blok', '\\::: nie blok'],
    ['2 * 3 * 4 i snake_case', '2 \\* 3 \\* 4 i snake\\_case'],
    ['<b> & [x] `kod` a|b ~~c~~', '\\<b> \\& \\[x\\] \\`kod\\` a\\|b \\~\\~c\\~\\~'],
  ])('keeps the text %s as text', (value, markdown) => {
    expect(write(p(text(value)))).toBe(markdown);
  });

  it.each([
    [[text('a '), text('b ', 'bold'), text('c')], 'a **b** c'],
    [[text('a', 'bold'), text('b', 'italic')], '**a***b*'],
    [[text('a', 'bold'), text('b', 'bold', 'italic')], '**a*b***'],
    [[text('x'), text('(a)', 'bold'), text('y')], 'x(**a**)y'],
    [[text(' ', 'bold'), text('a')], 'a'],
    [[text('a-', 'bold', 'italic'), text(' b', 'italic')], '***a-*** *b*'],
    [[text('x!'), { type: 'text', text: 'a', marks: [{ type: 'link', attrs: { kind: 'cite', target: 'z1' } }] }], 'x\\![a](cite:z1)'],
    [[{ type: 'text', text: 'niżej', marks: [{ type: 'link', attrs: { kind: 'place', target: 'wieczorem' } }] }], '[niżej](#wieczorem)'],
  ])('writes formatting that markdown can read', (content, markdown) => {
    expect(write(p(...content))).toBe(markdown);
  });

  it('keeps hard breaks inside the text and drops those around it', () => {
    const br = { type: 'hardBreak' };
    expect(write(p(br, text('a'), br, text('- b'), br))).toBe('a\\\n\\- b');
  });

  it('keeps two lists in a row apart', () => {
    const list = (type: string, value: string): DocNode => ({ type, content: [item(p(text(value)))] });
    expect(write(list('bulletList', 'a'), list('bulletList', 'b'), list('bulletList', 'c'))).toBe('- a\n\n* b\n\n- c');
    expect(write(list('orderedList', 'a'), list('orderedList', 'b'))).toBe('1. a\n\n1) b');
  });

  it('writes a step with a picture and a nested list', () => {
    const nested = { type: 'bulletList', content: [item(p(text('b')))] };
    const picture = { type: 'image', attrs: { media: 'M', alt: 'opis', caption: 'a "b"' } };
    expect(write({ type: 'orderedList', attrs: { start: 9 }, content: [item(p(text('a')), nested), item(p(text('c')), picture)] })).toBe(
      '9. a\n   - b\n10. c\n\n    ![opis](media:M "a \\"b\\"")',
    );
  });

  it('gives a nested list with other numbers an empty line, without which it would be text', () => {
    const nested = { type: 'orderedList', attrs: { start: 5 }, content: [item(p(text('b')))] };
    expect(write({ type: 'bulletList', content: [item(p(text('a')), nested)] })).toBe('- a\n\n  5. b');
  });

  it('puts typographic quotation marks in a field, which has no escapes', () => {
    expect(write({ type: 'stat', attrs: { id: 's', value: '7', label: 'mówi "tak"\ni już' } })).toBe(':::stat{#s value="7" label="mówi „tak” i już"}\n:::');
  });

  it('keeps a table a table', () => {
    const cell = (type: string, value: string): DocNode => ({ type, content: [p(text(value), { type: 'hardBreak' }, text('x'))] });
    expect(
      write({ type: 'table', content: [{ type: 'tableRow', content: [cell('tableHeader', 'a|b')] }, { type: 'tableRow', content: [cell('tableCell', 'c')] }] }),
    ).toBe('| a\\|b x |\n| --- |\n| c x |');
  });
});
