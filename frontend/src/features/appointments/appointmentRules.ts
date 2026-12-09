import { ApiError } from '@/shared/api/ApiError';
import type { Appointment, AppointmentStatus } from './api';

export const statusTone: Record<AppointmentStatus, 'success' | 'warning' | 'muted' | 'neutral'> = {
  Scheduled: 'neutral',
  PendingPayment: 'warning',
  Completed: 'success',
  NoShow: 'warning',
  Cancelled: 'muted',
  LateCancelled: 'muted',
  HoldExpired: 'muted',
};

/** Statuses that no longer block the time (shown muted in the calendar). */
export const inactiveStatuses: readonly AppointmentStatus[] = [
  'Cancelled',
  'LateCancelled',
  'HoldExpired',
];

// The trainer may book despite these rules (docs/domain.md §5); a real overlap can never be overridden.
const overridableCodes = new Set([
  'Appointments.OutsideAvailability',
  'Appointments.DuringTimeOff',
  'Appointments.BufferConflict',
]);

export function isOverridable(error: unknown): boolean {
  return error instanceof ApiError && overridableCodes.has(error.code);
}

export function durationMinutes(appointment: Pick<Appointment, 'start' | 'end'>): number {
  return Math.round((Date.parse(appointment.end) - Date.parse(appointment.start)) / 60_000);
}

export function hasStarted(appointment: Pick<Appointment, 'start'>, now = Date.now()): boolean {
  return Date.parse(appointment.start) <= now;
}
