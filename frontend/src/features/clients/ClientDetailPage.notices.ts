export type Notice = 'created' | 'saved' | 'invited' | 'archived' | 'reactivated';

/** Navigation state that makes the detail page show a confirmation after creating/editing. */
export const createdNotice = { notice: 'created' } as const;
export const savedNotice = { notice: 'saved' } as const;

export function initialNotice(state: unknown): Notice | undefined {
  if (typeof state === 'object' && state !== null && 'notice' in state) {
    const { notice } = state;
    return notice === 'created' || notice === 'saved' ? notice : undefined;
  }
  return undefined;
}
