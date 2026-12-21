import { inject, Injectable, InjectionToken, signal } from '@angular/core';
import { Config } from './config';

/**
 * The window of the main application; null when the panel runs on its own.
 * A function, because Angular looks into the values it injects and the browser forbids that for a window of another origin.
 */
export const HOST_WINDOW = new InjectionToken<() => Pick<Window, 'postMessage'> | null>('HOST_WINDOW', {
  providedIn: 'root',
  factory: () => () => (window.parent === window ? null : window.parent),
});

type Request = 'materials-editorial:ready' | 'materials-editorial:token-expired';

const TOKEN_MESSAGE = 'materials-editorial:token';
const ANSWER_TIMEOUT_MS = 30_000;

/** The token of the user, given by the main application through `postMessage` and kept in memory only. */
@Injectable({ providedIn: 'root' })
export class TokenBridge {
  private readonly config = inject(Config);
  private readonly host = inject(HOST_WINDOW)();
  private token: string | null = null;
  private pending: PromiseWithResolvers<string> | null = null;

  readonly state = signal<'waiting' | 'ready' | 'no-host' | 'no-answer'>('waiting');
  readonly scopes = signal<ReadonlySet<string> | null>(null);

  start(): void {
    window.addEventListener('message', event => this.receive(event));
    if (!this.host && !this.config.devTokenUrl) {
      this.state.set('no-host');
      return;
    }
    this.ask('materials-editorial:ready').catch(() => undefined); // the state tells the user
  }

  current(): Promise<string> {
    return this.token ? Promise.resolve(this.token) : this.ask('materials-editorial:ready');
  }

  /** A token other than the one the API has just refused. */
  renew(refused: string): Promise<string> {
    if (this.token === refused) this.token = null;
    return this.token ? Promise.resolve(this.token) : this.ask('materials-editorial:token-expired');
  }

  private ask(type: Request): Promise<string> {
    if (this.pending) return this.pending.promise;
    const pending = (this.pending = Promise.withResolvers<string>());
    const timeout = setTimeout(() => this.fail(), ANSWER_TIMEOUT_MS);
    pending.promise.finally(() => clearTimeout(timeout)).catch(() => undefined);

    if (this.host) {
      // The browser delivers the message only to the origin that really is the parent.
      for (const origin of this.config.hostOrigins) this.host.postMessage({ type }, origin);
    } else if (this.config.devTokenUrl) {
      this.fetchTestToken(this.config.devTokenUrl).catch(() => this.fail());
    } else {
      this.fail();
    }
    return pending.promise;
  }

  private receive(event: MessageEvent): void {
    if (event.source !== this.host || !this.host) return;
    if (!this.config.hostOrigins.includes(event.origin)) return;
    const { type, token } = (event.data ?? {}) as { type?: unknown; token?: unknown };
    if (type === TOKEN_MESSAGE && typeof token === 'string' && token) this.accept(token);
  }

  private accept(token: string): void {
    this.token = token;
    this.scopes.set(scopesOf(token));
    this.state.set('ready');
    this.pending?.resolve(token);
    this.pending = null;
  }

  private fail(): void {
    this.state.set(this.host || this.config.devTokenUrl ? 'no-answer' : 'no-host');
    this.pending?.reject(new Error('Aplikacja główna nie przekazała tokenu.'));
    this.pending = null;
  }

  private async fetchTestToken(url: string): Promise<void> {
    const response = await fetch(url);
    if (!response.ok) throw new Error(`${response.status}`);
    this.accept(((await response.json()) as { accessToken: string }).accessToken);
  }
}

/** Scopes of a JWT: the claim `scope` is a text with spaces or a list of such texts. */
export function scopesOf(token: string): ReadonlySet<string> | null {
  try {
    const payload = token.split('.')[1].replaceAll('-', '+').replaceAll('_', '/');
    const { scope } = JSON.parse(atob(payload)) as { scope?: string | string[] };
    return new Set([scope ?? []].flat().flatMap(value => value.split(' ')).filter(Boolean));
  } catch {
    return null;
  }
}
