import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { clientPackageKeys } from '@/features/packages';
import { api, unwrap } from '@/shared/api/client';
import type { components } from '@/shared/api/schema';

export type Appointment = components['schemas']['AppointmentDto'];
export type AppointmentStatus = components['schemas']['AppointmentStatus'];
export type CreateAppointmentRequest = components['schemas']['CreateAppointmentRequest'];
export type Slot = components['schemas']['SlotDto'];

export const TO_REVIEW_PAGE_SIZE = 25;

export const appointmentKeys = {
  all: ['appointments'] as const,
  range: (from: string, to: string) => [...appointmentKeys.all, 'range', { from, to }] as const,
  toReview: (page: number) => [...appointmentKeys.all, 'to-review', page] as const,
  // Under `all`: every appointment change also changes the free slots.
  slots: (date: string, durationMinutes: number) =>
    [...appointmentKeys.all, 'slots', { date, durationMinutes }] as const,
};

/** Calendar: appointments intersecting the days `from`–`to` (practice time zone, inclusive). */
export function useTrainerAppointments(from: string, to: string) {
  return useQuery({
    queryKey: appointmentKeys.range(from, to),
    queryFn: () =>
      unwrap(api.GET('/api/trainer/appointments', { params: { query: { from, to } } })),
    placeholderData: keepPreviousData,
  });
}

/** Scheduled appointments that have started and still need to be marked completed or no-show. */
export function useAppointmentsToReview(page: number) {
  return useQuery({
    queryKey: appointmentKeys.toReview(page),
    queryFn: () =>
      unwrap(
        api.GET('/api/trainer/appointments/to-review', {
          params: { query: { page, pageSize: TO_REVIEW_PAGE_SIZE } },
        }),
      ),
    placeholderData: keepPreviousData,
  });
}

/** Free slots on one day (no client rules such as lead time). Disabled until date and duration are known. */
export function useTrainerSlots(date: string | undefined, durationMinutes: number | undefined) {
  return useQuery({
    queryKey: appointmentKeys.slots(date ?? '', durationMinutes ?? 0),
    queryFn: () =>
      unwrap(
        api.GET('/api/trainer/slots', {
          params: { query: { from: date, to: date, durationMinutes } },
        }),
      ),
    enabled: date !== undefined && durationMinutes !== undefined,
  });
}

/** Appointments use and release package credits, so the packages are refreshed too. */
function useInvalidateAppointments() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: appointmentKeys.all }),
      queryClient.invalidateQueries({ queryKey: clientPackageKeys.all }),
    ]);
}

export function useCreateAppointment() {
  const invalidate = useInvalidateAppointments();
  return useMutation({
    mutationFn: (request: CreateAppointmentRequest) =>
      unwrap(api.POST('/api/trainer/appointments', { body: request })),
    onSuccess: invalidate,
  });
}

export interface RescheduleVariables {
  appointment: Pick<Appointment, 'id' | 'version'>;
  start: string;
  allowRuleOverride: boolean;
}

export function useRescheduleAppointment() {
  const invalidate = useInvalidateAppointments();
  return useMutation({
    mutationFn: ({ appointment, start, allowRuleOverride }: RescheduleVariables) =>
      unwrap(
        api.POST('/api/trainer/appointments/{id}/reschedule', {
          params: { path: { id: appointment.id } },
          body: { start, version: appointment.version, allowRuleOverride },
        }),
      ),
    // Also after a failure: a 409 means the appointment changed, so the dialog needs the new version.
    onSettled: invalidate,
  });
}

export type AppointmentAction =
  { kind: 'cancel' | 'lateCancel'; reason: string | null } | { kind: 'complete' | 'noShow' };

export interface AppointmentActionVariables {
  appointment: Pick<Appointment, 'id' | 'version'>;
  action: AppointmentAction;
}

/** Status changes: cancel (credit back), late cancel (credit used), completed, no-show. */
export function useAppointmentAction() {
  const invalidate = useInvalidateAppointments();
  return useMutation({
    mutationFn: ({ appointment: { id, version }, action }: AppointmentActionVariables) => {
      const path = { params: { path: { id } } };
      switch (action.kind) {
        case 'cancel':
          return unwrap(
            api.POST('/api/trainer/appointments/{id}/cancel', {
              ...path,
              body: { reason: action.reason, version },
            }),
          );
        case 'lateCancel':
          return unwrap(
            api.POST('/api/trainer/appointments/{id}/late-cancel', {
              ...path,
              body: { reason: action.reason, version },
            }),
          );
        case 'complete':
          return unwrap(
            api.POST('/api/trainer/appointments/{id}/complete', { ...path, body: { version } }),
          );
        case 'noShow':
          return unwrap(
            api.POST('/api/trainer/appointments/{id}/no-show', { ...path, body: { version } }),
          );
      }
    },
    onSettled: invalidate,
  });
}

export type MyAppointment = components['schemas']['MyAppointmentDto'];

export const MY_APPOINTMENTS_PAGE_SIZE = 10;

/** Under `['me']` like the client's packages and payments (see shop `myKeys`). */
export const myAppointmentKeys = {
  all: ['me', 'appointments'] as const,
  list: (upcoming: boolean, page: number) =>
    [...myAppointmentKeys.all, { upcoming, page }] as const,
};

/** Client: upcoming (soonest first) or past and cancelled (newest first) own appointments. */
export function useMyAppointments(upcoming: boolean, page: number) {
  return useQuery({
    queryKey: myAppointmentKeys.list(upcoming, page),
    queryFn: () =>
      unwrap(
        api.GET('/api/me/appointments', {
          params: { query: { upcoming, page, pageSize: MY_APPOINTMENTS_PAGE_SIZE } },
        }),
      ),
    placeholderData: keepPreviousData,
  });
}

export function useCancelMyAppointment() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, reason }: { id: string; reason: string | null }) =>
      unwrap(
        api.POST('/api/me/appointments/{id}/cancel', {
          params: { path: { id } },
          body: { reason },
        }),
      ),
    // A cancellation releases the credit (me/packages) and frees the slot (me/slots) too.
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['me'] }),
  });
}
