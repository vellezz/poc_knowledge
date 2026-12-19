import { TestBed } from '@angular/core/testing';
import { Api, ok } from './api';
import { ApiError } from './api-error';
import { Config } from './config';
import { HOST_WINDOW, TokenBridge } from './token-bridge';

const HOST = 'https://app.test';

function setup(host: { postMessage: ReturnType<typeof vi.fn> } | null, devTokenUrl = '') {
  TestBed.configureTestingModule({ providers: [{ provide: HOST_WINDOW, useValue: () => host }] });
  TestBed.inject(Config).use({ apiUrl: 'https://bff.test/', hostOrigins: HOST, devTokenUrl });
  const bridge = TestBed.inject(TokenBridge);
  bridge.start();
  return { bridge, api: TestBed.inject(Api) };
}

function say(source: unknown, token: string, origin = HOST) {
  window.dispatchEvent(
    Object.assign(new Event('message'), { origin, source, data: { type: 'materials-editorial:token', token } }),
  );
}

const json = (status: number, body: unknown) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } });

describe('token and API', () => {
  const host = { postMessage: vi.fn() };
  const fetched = vi.fn<(request: Request) => Promise<Response>>();

  beforeEach(() => {
    host.postMessage.mockReset();
    fetched.mockReset();
    vi.stubGlobal('fetch', fetched);
  });
  afterEach(() => vi.unstubAllGlobals());

  it('announces itself only to the allowed origin and waits for the token before the first call', async () => {
    const { bridge, api } = setup(host);
    expect(host.postMessage.mock.calls).toEqual([[{ type: 'materials-editorial:ready' }, HOST]]);
    fetched.mockImplementation(async () => json(200, { items: [] }));

    const call = ok(api.get('/v1/materials/editorial/languages'));
    await Promise.resolve();
    expect(fetched).not.toHaveBeenCalled();
    say(host, 'T1');

    expect(await call).toEqual({ items: [] });
    expect(fetched.mock.calls[0][0].headers.get('Authorization')).toBe('Bearer T1');
    expect(bridge.state()).toBe('ready');
  });

  it('works with a window of another origin, which lets nobody read its properties', () => {
    const foreign = new Proxy(host, {
      get(target, name) {
        if (name !== 'postMessage') throw new DOMException(`Blocked: ${String(name)}`, 'SecurityError');
        return target.postMessage;
      },
    });
    expect(() => setup(foreign)).not.toThrow();
    expect(host.postMessage).toHaveBeenCalledWith({ type: 'materials-editorial:ready' }, HOST);
  });

  it('ignores a token from a foreign origin and from another window', () => {
    const { bridge } = setup(host);
    say(host, 'EVIL', 'https://evil.test');
    say({}, 'EVIL');
    expect(bridge.state()).toBe('waiting');
  });

  it('asks for a new token after 401 and repeats the save with the same body', async () => {
    const { api } = setup(host);
    say(host, 'OLD');
    const bodies: string[] = [];
    fetched.mockImplementation(async request => {
      bodies.push(await request.text());
      return request.headers.get('Authorization') === 'Bearer NEW' ? json(200, { rowVersion: '2' }) : new Response(null, { status: 401 });
    });
    host.postMessage.mockImplementation((message: { type: string }) => {
      if (message.type === 'materials-editorial:token-expired') queueMicrotask(() => say(host, 'NEW'));
    });

    const saved = await ok(
      api.post('/v1/materials/editorial/contents', { body: { type: 'article' } }) as Promise<{ data?: unknown; response: Response }>,
    );

    expect(saved).toEqual({ rowVersion: '2' });
    expect(bodies).toEqual(['{"type":"article"}', '{"type":"article"}']);
  });

  it('asks once when several calls are refused together', async () => {
    const { api } = setup(host);
    say(host, 'OLD');
    host.postMessage.mockClear();
    fetched.mockImplementation(async request =>
      request.headers.get('Authorization') === 'Bearer NEW' ? json(200, {}) : new Response(null, { status: 401 }),
    );
    const calls = Promise.all([ok(api.get('/v1/materials/editorial/languages')), ok(api.get('/v1/materials/editorial/experiences'))]);
    await vi.waitFor(() => expect(host.postMessage).toHaveBeenCalled());
    say(host, 'NEW');
    await calls;
    expect(host.postMessage).toHaveBeenCalledTimes(1);
  });

  it('turns a refusal into an error with the message and the items of the service', async () => {
    const { api } = setup(host);
    say(host, 'T');
    fetched.mockResolvedValue(json(422, { code: 'validation_failed', detail: 'Popraw treść.', errors: [{ code: 'x', message: 'Zły blok', line: 3 }] }));
    const error = await ok(api.get('/v1/materials/editorial/languages')).catch(e => e as ApiError);
    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ status: 422, code: 'validation_failed', message: 'Popraw treść.', items: [{ line: 3 }] });
  });

  it('says that it needs a main application when opened on its own', () => {
    expect(setup(null).bridge.state()).toBe('no-host');
  });

  it('takes the test token when run without a main application', async () => {
    fetched.mockResolvedValue(json(200, { accessToken: 'DEV' }));
    const { bridge } = setup(null, 'https://bff.test/dev/token');
    expect(await bridge.current()).toBe('DEV');
  });
});
