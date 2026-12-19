import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { afterAll, afterEach, beforeAll, beforeEach } from 'vitest';
import { i18n } from '@/shared/i18n/i18n';
import { server } from './server';

// Lazy route modules (e.g. with the date picker) are transformed on first use; under a parallel full run that can
// exceed the 1 s default of findBy*/waitFor.
configure({ asyncUtilTimeout: 3000 });

// Tests render the mobile-first phone layout: no media query matches, independent of jsdom's own
// `matchMedia` (1024px wide window). A test can override `window.matchMedia` for a desktop layout.
function phoneMatchMedia(media: string): MediaQueryList {
  const list: Omit<MediaQueryList, 'addListener' | 'removeListener'> = {
    media,
    matches: false,
    onchange: null,
    addEventListener: () => undefined,
    removeEventListener: () => undefined,
    dispatchEvent: () => false,
  };
  return list as MediaQueryList;
}

beforeAll(() => {
  server.listen({ onUnhandledFrame: 'error' });
});

beforeEach(async () => {
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: phoneMatchMedia,
  });
  await i18n.changeLanguage('de');
});

afterEach(() => {
  cleanup();
  server.resetHandlers();
  localStorage.clear();
  for (const cookie of document.cookie.split('; ').filter(Boolean)) {
    document.cookie = `${cookie.split('=')[0] ?? ''}=; path=/; expires=Thu, 01 Jan 1970 00:00:00 GMT`;
  }
});

afterAll(() => {
  server.close();
});
