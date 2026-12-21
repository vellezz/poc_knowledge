import { HttpClient, HttpErrorResponse, type HttpInterceptorFn, provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { type EnvironmentProviders, inject, makeEnvironmentProviders, Injectable } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { client } from '../api/generated/client.gen';
import { ApiError } from './api-error';
import { Config } from './config';
import { TokenBridge } from './token-bridge';

/**
 * Every call to the Admin BFF carries the user's token; a refused token is replaced once and the call repeated.
 * A refusal reaches the caller as an {@link ApiError}. Interceptors speak RxJS, so this is the one place that does.
 */
const withToken: HttpInterceptorFn = (request, next) => {
  const config = inject(Config);
  // By the origin, not by the beginning of the address: `https://bff.example.com.evil.tld` begins the same way.
  if (!config.apiUrl || new URL(request.url, location.href).origin !== new URL(config.apiUrl, location.href).origin) return next(request);
  const bridge = inject(TokenBridge);
  const send = (token: string) => next(request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }));
  const renewed = (token: string) => (error: unknown) =>
    error instanceof HttpErrorResponse && error.status === 401 ? from(bridge.renew(token)).pipe(switchMap(send)) : throwError(() => error);
  return from(bridge.current()).pipe(
    switchMap(token => send(token).pipe(catchError(renewed(token)))),
    catchError((error: unknown) => throwError(() => (error instanceof HttpErrorResponse ? ApiError.from(error.status, error.error) : error))),
  );
};

export function provideApi(): EnvironmentProviders {
  return makeEnvironmentProviders([provideHttpClient(withFetch(), withInterceptors([withToken]))]);
}

/** The generated client of the Admin BFF learns its address when the settings of the deployment are known. */
export function startApi(): void {
  client.setConfig({ baseUrl: inject(Config).apiUrl, httpClient: inject(HttpClient) });
}

/** Sending of files with the progress shown, which `fetch` cannot tell. */
@Injectable({ providedIn: 'root' })
export class Uploads {
  private readonly bridge = inject(TokenBridge);
  private readonly config = inject(Config);

  async send<T>(method: 'POST' | 'PUT', path: string, file: File, { progress, signal }: Sending = {}): Promise<T> {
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

/** The body of a successful answer; a refusal is thrown. */
export async function ok<T>(call: Promise<{ data?: T; error?: unknown }>): Promise<T> {
  const result = await call;
  if ('error' in result) throw result.error;
  return result.data as T;
}
