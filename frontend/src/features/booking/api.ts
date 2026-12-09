import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, unwrap } from '@/shared/api/client';
import type { components } from '@/shared/api/schema';

export type Slot = components['schemas']['SlotDto'];

/** Book with a credit (`clientPackageId`) or book & pay a single session (`packageId`). */
export type BookingChoice = { clientPackageId: string } | { packageId: string };

export const bookingKeys = {
  // Under the client's `['me']` keys, so bookings and cancellations refresh the slots too.
  slots: (from: string, to: string, choice: BookingChoice) =>
    ['me', 'slots', { from, to, ...choice }] as const,
};

/** Bookable slots (lead time, horizon and package validity applied by the API). */
export function useMySlots(from: string, to: string, choice: BookingChoice) {
  return useQuery({
    queryKey: bookingKeys.slots(from, to, choice),
    queryFn: () => unwrap(api.GET('/api/me/slots', { params: { query: { from, to, ...choice } } })),
  });
}

export function useBookWithCredit() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: { start: string; clientPackageId: string }) =>
      unwrap(api.POST('/api/me/appointments', { body: request })),
    // Appointments, credits (me/packages) and slots have changed; on failure the slot may be gone.
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['me'] }),
  });
}

export function useBookAndPay() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (request: { start: string; packageId: string }) => {
      const created = await unwrap(api.POST('/api/me/appointments/checkout', { body: request }));
      if (!created) {
        throw new Error('The API did not return a checkout URL.');
      }
      return created;
    },
    onError: () => queryClient.invalidateQueries({ queryKey: ['me', 'slots'] }),
  });
}
