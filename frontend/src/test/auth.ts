import { http, HttpResponse } from 'msw';
import type { components } from '@/shared/api/schema';
import { server } from './server';

type CurrentUser = components['schemas']['CurrentUserDto'];

export function testUser(
  role: 'Trainer' | 'Client',
  overrides: Partial<CurrentUser> = {},
): CurrentUser {
  return {
    userId: '0193a6c4-0000-7000-8000-000000000001',
    email: `${role.toLowerCase()}@test.local`,
    roles: [role],
    clientId: role === 'Client' ? '0193a6c4-0000-7000-8000-0000000000c1' : null,
    displayName: `${role} Test`,
    language: null,
    ...overrides,
  };
}

/** Makes `GET /api/auth/me` return this user for the rest of the test. */
export function signInAs(role: 'Trainer' | 'Client', overrides: Partial<CurrentUser> = {}) {
  const user = testUser(role, overrides);
  server.use(http.get('/api/auth/me', () => HttpResponse.json(user)));
  return user;
}
