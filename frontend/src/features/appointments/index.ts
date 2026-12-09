/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const appointmentsPages = {
  calendar: () => import('./CalendarPage'),
  toReview: () => import('./ToReviewPage'),
  mine: () => import('./MyAppointmentsPage'),
};
