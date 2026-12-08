/** Leaves the app for an external URL (e.g. Stripe Checkout). Wrapped so tests can mock it. */
export function redirectTo(url: string): void {
  window.location.assign(url);
}
