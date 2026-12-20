import { contains, matched } from './search';

describe('search in names', () => {
  const marked = (text: string, query: string) => matched(text, query).map(({ text, found }) => (found ? `[${text}]` : text)).join('');

  it('marks every match, also written without Polish letters', () => {
    expect(marked('Łóżko i łóżeczko', 'loz')).toBe('[Łóż]ko i [łóż]eczko');
    expect(marked('Sen', '')).toBe('Sen');
    expect(marked('Sen', 'ból')).toBe('Sen');
  });

  it('knows whether a text contains the words', () => {
    expect(contains('Dlaczego sen jest ważny', 'WAZNY')).toBe(true);
    expect(contains('Dlaczego sen jest ważny', 'ból')).toBe(false);
  });
});
