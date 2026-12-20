import type { Block } from '../../shared/editor/body';
import { compareBlocks, compareText } from './compare';

const paragraph = (text: string): Block => ({ type: 'paragraph', spans: [{ text }] });
const marked = (pieces: { text: string; changed: boolean }[]) => pieces.map(({ text, changed }) => (changed ? `[${text}]` : text)).join('');

describe('comparison of versions', () => {
  it('keeps equal blocks together around an added and a removed one', () => {
    const rows = compareBlocks([paragraph('A'), paragraph('B'), { type: 'divider' }], [{ type: 'heading', level: 2, text: 'H' }, paragraph('A'), { type: 'divider' }]);
    expect(rows.map(({ kind, label }) => [kind, label])).toEqual([
      ['added', 'Nagłówek'],
      ['same', 'Akapit'],
      ['removed', 'Akapit'],
      ['same', 'Linia'],
    ]);
  });

  it('marks the words changed inside a block', () => {
    const [row] = compareBlocks([paragraph('Śpij osiem godzin.')], [paragraph('Śpij siedem godzin.')]);
    expect(row.kind).toBe('changed');
    expect(marked(row.left)).toBe('Śpij [osiem] godzin.');
    expect(marked(row.right)).toBe('Śpij [siedem] godzin.');
  });

  it('tells a change of formatting and of a link target', () => {
    const [bold] = compareBlocks([paragraph('A')], [{ type: 'paragraph', spans: [{ text: 'A', bold: true }] }]);
    expect(bold).toMatchObject({ kind: 'changed', formatting: true });
    const link = (target: string): Block => ({ type: 'paragraph', spans: [{ text: 'A', link: { kind: 'url', target } }] });
    expect(compareBlocks([link('https://a')], [link('https://b')])[0]).toMatchObject({ kind: 'changed', formatting: false });
  });

  it('does not count a new id of an element as a change', () => {
    const stat = (id: string): Block => ({ type: 'stat', id, value: '8 h', label: 'snu' });
    expect(compareBlocks([stat('a')], [stat('b')])[0].kind).toBe('same');
  });

  it('compares with an empty text', () => {
    expect(compareText('', 'Nowe').map(marked)).toEqual(['', '[Nowe]']);
  });
});
