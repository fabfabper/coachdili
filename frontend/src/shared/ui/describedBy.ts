/** The `aria-describedby` value for a control with optional hint and error. */
export function describedBy(
  ids: { hintId: string; errorId: string },
  hint?: string,
  error?: string,
): string | undefined {
  return [hint && ids.hintId, error && ids.errorId].filter(Boolean).join(' ') || undefined;
}
