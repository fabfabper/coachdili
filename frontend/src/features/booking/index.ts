/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const bookingPages = {
  book: () => import('./BookingPage'),
};
