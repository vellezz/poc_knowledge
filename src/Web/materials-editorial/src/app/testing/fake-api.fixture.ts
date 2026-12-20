import { TestBed } from '@angular/core/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from '../app.routes';
import { provideApi, startApi } from '../core/api';
import { Config } from '../core/config';
import { HOST_WINDOW, TokenBridge } from '../core/token-bridge';

export interface Call {
  key: string;
  url: URL;
  body: any; // eslint-disable-line @typescript-eslint/no-explicit-any
  headers: Headers;
}

type Answer = unknown | ((call: Call) => unknown);

export const refusal = (status: number, body: unknown) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } });

/** The words on a button, without the hint in small letters next to them. */
export const wordsOn = (button: Element) =>
  button.getAttribute('aria-label') ?? ([...button.childNodes].filter(node => node.nodeType === Node.TEXT_NODE).map(node => node.textContent).join('').trim() || button.textContent!.trim());

const tokenWith = (scope: string) => `h.${btoa(JSON.stringify({ scope }))}.s`;

/** The panel with a token already given and the answers of the API keyed by method and path; without scopes the token cannot be read. */
export function fakeApi(answers: Record<string, Answer>, scopes?: string): Call[] {
  const calls: Call[] = [];
  const host = { postMessage: () => undefined };
  const all: Record<string, Answer> = {
    'GET /v1/materials/editorial/languages': { items: [{ code: 'pl', name: 'polski' }, { code: 'en', name: 'angielski' }] },
    'GET /v1/materials/editorial/experiences': { items: [{ code: 'mental', name: 'Mental' }] },
    'GET /v1/materials/editorial/tags': { items: [{ code: 'sen', language: 'pl', name: 'Sen' }] },
    'GET /v1/materials/editorial/persons': { items: [] },
    'GET /v1/materials/editorial/where-used/media': { items: [] },
    'POST /v1/media/resolve': { items: [] },
    ...answers,
  };
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = new Request(input, init);
    const url = new URL(request.url);
    const text = await request.clone().text();
    const call: Call = { key: `${request.method} ${url.pathname}`, url, body: text.startsWith('{') ? JSON.parse(text) : text, headers: request.headers };
    calls.push(call);
    const answer = all[call.key];
    const value = typeof answer === 'function' ? answer(call) : answer;
    if (value instanceof Response) return value;
    return value === undefined ? refusal(404, { detail: `Brak ${call.key}` }) : refusal(200, value);
  });
  // jsdom has no modal dialogs.
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
    this.open = true;
  };
  HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) {
    this.open = false;
    this.dispatchEvent(new Event('close'));
  };
  // Neither boxes next to a place, nor the places themselves.
  for (const [method, newState] of [['showPopover', 'open'], ['hidePopover', 'closed']] as const) {
    HTMLElement.prototype[method] ??= function (this: HTMLElement) {
      this.dispatchEvent(Object.assign(new Event('beforetoggle'), { newState }));
    };
  }
  Range.prototype.getClientRects ??= () => [new DOMRect()] as unknown as DOMRectList;
  Range.prototype.getBoundingClientRect ??= () => new DOMRect();
  TestBed.configureTestingModule({ providers: [provideApi(), provideRouter(routes, withComponentInputBinding()), { provide: HOST_WINDOW, useValue: () => host }] });
  TestBed.inject(Config).use({ apiUrl: 'https://bff.test', hostOrigins: 'https://app.test' });
  TestBed.runInInjectionContext(startApi);
  TestBed.inject(TokenBridge).start();
  window.dispatchEvent(
    Object.assign(new Event('message'), { origin: 'https://app.test', source: host, data: { type: 'materials-editorial:token', token: scopes === undefined ? 'T' : tokenWith(scopes) } }),
  );
  return calls;
}
