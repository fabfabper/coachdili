import { http, HttpResponse } from 'msw';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { TEST_XSRF_TOKEN } from '@/test/handlers';
import { server } from '@/test/server';
import { ApiError } from './ApiError';
import { createApiClient, onUnauthorized, unwrap, XSRF_HEADER_NAME } from './client';

interface NoParameters {
  query?: never;
  header?: never;
  path?: never;
  cookie?: never;
}

interface Thing {
  name: string;
}

interface TestPaths {
  '/api/things': {
    parameters: NoParameters;
    get: {
      parameters: NoParameters;
      requestBody?: never;
      responses: {
        200: { headers: Record<string, unknown>; content: { 'application/json': Thing } };
        default: {
          headers: Record<string, unknown>;
          content: { 'application/problem+json': unknown };
        };
      };
    };
    post: {
      parameters: NoParameters;
      requestBody: { content: { 'application/json': Thing } };
      responses: {
        204: { headers: Record<string, unknown>; content?: never };
        default: {
          headers: Record<string, unknown>;
          content: { 'application/problem+json': unknown };
        };
      };
    };
  };
  '/api/auth/login': {
    parameters: NoParameters;
    post: {
      parameters: NoParameters;
      requestBody?: never;
      responses: {
        204: { headers: Record<string, unknown>; content?: never };
        default: {
          headers: Record<string, unknown>;
          content: { 'application/problem+json': unknown };
        };
      };
    };
  };
}

const client = createApiClient<TestPaths>();

function setCookie(name: string, value: string) {
  document.cookie = `${name}=${encodeURIComponent(value)}; path=/`;
}

afterEach(() => {
  document.cookie = 'XSRF-TOKEN=; path=/; expires=Thu, 01 Jan 1970 00:00:00 GMT';
});

describe('api client', () => {
  it('sends the XSRF cookie value as header on mutating requests', async () => {
    setCookie('XSRF-TOKEN', 'token/with+chars');
    let header: string | null = null;
    server.use(
      http.post('/api/things', ({ request }) => {
        header = request.headers.get(XSRF_HEADER_NAME);
        return new HttpResponse(null, { status: 204 });
      }),
    );

    await unwrap(client.POST('/api/things', { body: { name: 'x' } }));

    expect(header).toBe('token/with+chars');
  });

  it('requests an XSRF token first when the browser has none yet', async () => {
    let header: string | null = null;
    server.use(
      http.post('/api/things', ({ request }) => {
        header = request.headers.get(XSRF_HEADER_NAME);
        return new HttpResponse(null, { status: 204 });
      }),
    );

    await unwrap(client.POST('/api/things', { body: { name: 'x' } }));

    expect(header).toBe(TEST_XSRF_TOKEN);
  });

  it('retries once with a fresh XSRF token when the stored one is rejected', async () => {
    setCookie('XSRF-TOKEN', 'stale-token');
    const received: { token: string | null; body: unknown }[] = [];
    server.use(
      http.post('/api/things', async ({ request }) => {
        const token = request.headers.get(XSRF_HEADER_NAME);
        received.push({ token, body: await request.json() });
        return token === TEST_XSRF_TOKEN
          ? new HttpResponse(null, { status: 204 })
          : HttpResponse.json(
              { status: 400, code: 'Common.AntiforgeryTokenInvalid' },
              { status: 400 },
            );
      }),
    );

    await unwrap(client.POST('/api/things', { body: { name: 'x' } }));

    expect(received).toEqual([
      { token: 'stale-token', body: { name: 'x' } },
      { token: TEST_XSRF_TOKEN, body: { name: 'x' } },
    ]);
  });

  it('does not retry other validation errors', async () => {
    setCookie('XSRF-TOKEN', 'token');
    let calls = 0;
    server.use(
      http.post('/api/things', () => {
        calls++;
        return HttpResponse.json({ status: 400, code: 'Common.ValidationFailed' }, { status: 400 });
      }),
    );

    await expect(unwrap(client.POST('/api/things', { body: { name: '' } }))).rejects.toMatchObject({
      status: 400,
    });

    expect(calls).toBe(1);
  });

  it('does not send the XSRF header on safe requests', async () => {
    setCookie('XSRF-TOKEN', 'token');
    let header: string | null = 'unset';
    server.use(
      http.get('/api/things', ({ request }) => {
        header = request.headers.get(XSRF_HEADER_NAME);
        return HttpResponse.json({ name: 'x' });
      }),
    );

    const thing = await unwrap(client.GET('/api/things'));

    expect(thing).toEqual({ name: 'x' });
    expect(header).toBeNull();
  });

  it('throws an ApiError built from the problem details', async () => {
    server.use(
      http.post('/api/things', () =>
        HttpResponse.json(
          {
            status: 400,
            title: 'One or more validation errors occurred.',
            code: 'Common.ValidationFailed',
            traceId: '00-abc-01',
            errors: { name: ['Things.NameRequired'] },
          },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    );

    const error = await unwrap(client.POST('/api/things', { body: { name: '' } })).catch(
      (e: unknown) => e,
    );

    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({
      status: 400,
      code: 'Common.ValidationFailed',
      traceId: '00-abc-01',
      errors: { name: ['Things.NameRequired'] },
    });
  });

  it('falls back to the unexpected error code when the error body is not a problem', async () => {
    server.use(http.get('/api/things', () => new HttpResponse(null, { status: 502 })));

    const error = await unwrap(client.GET('/api/things')).catch((e: unknown) => e);

    expect(error).toMatchObject({ status: 502, code: 'Common.Unexpected', errors: {} });
  });

  it('calls the unauthorized handler on 401', async () => {
    const handler = vi.fn();
    const unregister = onUnauthorized(handler);
    server.use(http.get('/api/things', () => new HttpResponse(null, { status: 401 })));

    await expect(unwrap(client.GET('/api/things'))).rejects.toMatchObject({ status: 401 });

    expect(handler).toHaveBeenCalledOnce();
    unregister();
  });

  it('leaves 401 responses of auth endpoints to the auth feature', async () => {
    const handler = vi.fn();
    const unregister = onUnauthorized(handler);
    server.use(http.post('/api/auth/login', () => new HttpResponse(null, { status: 401 })));

    await expect(unwrap(client.POST('/api/auth/login'))).rejects.toMatchObject({ status: 401 });

    expect(handler).not.toHaveBeenCalled();
    unregister();
  });
});
