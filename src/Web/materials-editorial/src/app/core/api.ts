import { inject, Injectable } from '@angular/core';
import createClient from 'openapi-fetch';
import type { components, paths } from '../api/schema';
import { ApiError } from './api-error';
import { Config } from './config';
import { TokenBridge } from './token-bridge';

export type Schemas = components['schemas'];

/** Calls of the Admin BFF with the user's token; a refused token is replaced once and the call repeated. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly bridge = inject(TokenBridge);
  private readonly config = inject(Config);

  private readonly client = createClient<paths>({
    baseUrl: this.config.apiUrl,
    fetch: request => this.send(() => request.clone()),
  });

  readonly get = this.client.GET;
  readonly post = this.client.POST;
  readonly put = this.client.PUT;
  readonly delete = this.client.DELETE;

  /** Sends a file; the generated client has no multipart bodies. */
  async upload<T>(method: 'POST' | 'PUT', path: string, file: File, { progress, signal }: Sending = {}): Promise<T> {
    const form = new FormData();
    form.append('file', file, file.name);
    const send = (token: string) => sendForm(method, this.config.apiUrl + path, form, token, progress, signal);
    const token = await this.bridge.current();
    const first = await send(token);
    const response = first.status === 401 ? await send(await this.bridge.renew(token)) : first;
    const body: unknown = await response.json().catch(() => null);
    if (!response.ok) throw ApiError.from(response.status, body);
    return body as T;
  }

  private async send(request: () => Request): Promise<Response> {
    const token = await this.bridge.current();
    const response = await fetch(withToken(request(), token));
    if (response.status !== 401) return response;
    return fetch(withToken(request(), await this.bridge.renew(token)));
  }
}

interface Sending {
  progress?: (percent: number) => void;
  signal?: AbortSignal;
}

/** `fetch` does not tell how much has been sent. */
function sendForm(method: string, url: string, form: FormData, token: string, progress?: (percent: number) => void, signal?: AbortSignal): Promise<Response> {
  return new Promise((resolve, reject) => {
    signal?.throwIfAborted();
    const request = new XMLHttpRequest();
    request.open(method, url);
    request.setRequestHeader('Authorization', `Bearer ${token}`);
    request.upload.onprogress = ({ loaded, total }) => progress?.(Math.round((100 * loaded) / total));
    request.onload = () => resolve(new Response(request.responseText || null, { status: request.status }));
    request.onerror = () => reject(new TypeError('Brak połączenia.'));
    signal?.addEventListener('abort', () => {
      request.abort();
      reject(signal.reason);
    });
    request.send(form);
  });
}

function withToken(request: Request, token: string): Request {
  request.headers.set('Authorization', `Bearer ${token}`);
  return request;
}

/** The body of a successful answer; a refusal becomes an {@link ApiError}. */
export async function ok<T>(call: Promise<{ data?: T; error?: unknown; response: Response }>): Promise<T> {
  const { data, error, response } = await call;
  if (!response.ok) throw ApiError.from(response.status, error);
  return data as T;
}
