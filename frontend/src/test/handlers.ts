import { http, HttpResponse, type HttpHandler } from 'msw';

export const TEST_XSRF_TOKEN = 'test-xsrf-token';

/** Default MSW handlers shared by all tests. Tests add scenario-specific ones with `server.use(...)`. */
export const handlers: HttpHandler[] = [
  // Like the API: issue the readable XSRF cookie (MSW cannot set cookies through response headers in jsdom).
  http.get('/api/auth/antiforgery', () => {
    document.cookie = `XSRF-TOKEN=${TEST_XSRF_TOKEN}; path=/`;
    return new HttpResponse(null, { status: 204 });
  }),
  // Anonymous by default; use `signInAs()` from `@/test/auth` for a signed-in user.
  http.get('/api/auth/me', () =>
    HttpResponse.json({ code: 'Auth.NotAuthenticated' }, { status: 401 }),
  ),
  http.get('/api/public/settings', () =>
    HttpResponse.json({
      practiceName: 'CoachDili',
      defaultLanguage: 'de',
      timeZone: 'Europe/Zurich',
      currency: 'CHF',
      onlinePaymentsEnabled: true,
      clientSelfBookingEnabled: true,
      cancellationDeadlineHours: 24,
      checkoutTimeoutMinutes: 30,
    }),
  ),
];
