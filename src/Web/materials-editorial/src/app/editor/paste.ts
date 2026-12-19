export interface Pasted {
  html: string;
  /** What the text loses, in the words of the editor; empty when nothing. */
  losses: string;
}

/** Fits the HTML of another program to the editor: the title is outside the text, so the headings start at the second level. */
export function fitPasted(source: string): Pasted {
  const page = new DOMParser().parseFromString(source, 'text/html');
  const shift = page.querySelector('h1') ? 1 : 0;
  const fits = !page.querySelector('h1, h6');
  for (const heading of page.querySelectorAll('h1, h2, h3, h4, h5, h6')) {
    const fitted = page.createElement(`h${Math.min(Number(heading.tagName[1]) + shift, 5)}`);
    fitted.append(...heading.childNodes);
    heading.replaceWith(fitted);
  }
  const images = page.querySelectorAll('img').length;
  const links = page.querySelectorAll('a[href^="http:"]').length;
  const losses = [
    images && `Obrazy (${images}) nie zostały wklejone. Dodaj je przyciskiem „+ Wstaw”, „Obraz”.`,
    links && `Linki bez https (${links}) zostały zwykłym tekstem.`,
  ];
  return { html: fits ? source : page.body.innerHTML, losses: losses.filter(Boolean).join(' ') };
}
