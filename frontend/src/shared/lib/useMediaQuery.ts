import { useSyncExternalStore } from 'react';

// Missing in some environments (e.g. jsdom): then no query matches, i.e. the phone layout.
function query(media: string): MediaQueryList | undefined {
  return typeof (window as Partial<Window>).matchMedia === 'function'
    ? window.matchMedia(media)
    : undefined;
}

/** Whether the media query currently matches, e.g. `useMediaQuery('(min-width: 64rem)')`. */
export function useMediaQuery(media: string): boolean {
  return useSyncExternalStore(
    (onChange) => {
      const list = query(media);
      list?.addEventListener('change', onChange);
      return () => list?.removeEventListener('change', onChange);
    },
    () => query(media)?.matches ?? false,
  );
}
