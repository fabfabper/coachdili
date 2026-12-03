import type { HttpHandler } from 'msw';

/** Default MSW handlers shared by all tests. Tests add scenario-specific ones with `server.use(...)`. */
export const handlers: HttpHandler[] = [];
