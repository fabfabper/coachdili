import { z } from 'zod';
import { addDays } from '@/shared/lib/timeZone';
import type { DayOfWeek } from './api';

/** Monday first (ISO week), like the API returns the rules. */
export const daysOfWeek = [
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
  'Sunday',
] as const satisfies readonly DayOfWeek[];

/** Mirrors the backend rule limit (WeeklyAvailability.MaxRules). */
export const MAX_RULES = 50;

const time = z.string().regex(/^([01]\d|2[0-3]):[0-5]\d$/, { error: 'Availability.TimeInvalid' });

const rule = z.object({ dayOfWeek: z.enum(daysOfWeek), startTime: time, endTime: time });

// Mirrors WeeklyAvailability.Replace for immediate feedback; the API stays authoritative.
export const availabilitySchema = z
  .object({ rules: z.array(rule).max(MAX_RULES, { error: 'Availability.TooManyRules' }) })
  .superRefine(({ rules }, context) => {
    rules.forEach((current, index) => {
      // HH:mm strings compare like times.
      if (current.endTime <= current.startTime) {
        context.addIssue({
          code: 'custom',
          path: ['rules', index, 'endTime'],
          message: 'Availability.EndNotAfterStart',
        });
        return;
      }
      const overlapsEarlier = rules
        .slice(0, index)
        .some(
          (other) =>
            other.dayOfWeek === current.dayOfWeek &&
            other.startTime < other.endTime &&
            other.startTime < current.endTime &&
            current.startTime < other.endTime,
        );
      if (overlapsEarlier) {
        context.addIssue({
          code: 'custom',
          path: ['rules', index, 'startTime'],
          message: 'Availability.Overlap',
        });
      }
    });
  });

export type AvailabilityFormValues = z.infer<typeof availabilitySchema>;

const date = z.string().regex(/^\d{4}-\d{2}-\d{2}$/, { error: 'Common.Required' });
const optionalTime = z.union([z.literal(''), time]);

/** Empty times mean whole days: from the start of the first day to the end of the last day. */
export const timeOffSchema = z
  .object({
    startDate: date,
    startTime: optionalTime,
    endDate: date,
    endTime: optionalTime,
    reason: z.string().trim().max(200, { error: 'TimeOff.ReasonTooLong' }),
  })
  .superRefine((values, context) => {
    const { start, end } = timeOffBounds(values);
    if (`${end.date}T${end.time}` <= `${start.date}T${start.time}`) {
      context.addIssue({ code: 'custom', path: ['endDate'], message: 'TimeOff.EndNotAfterStart' });
    }
  });

export type TimeOffFormValues = z.infer<typeof timeOffSchema>;

/** Wall-clock start and (exclusive) end in the practice time zone. */
export function timeOffBounds(
  values: Pick<TimeOffFormValues, 'startDate' | 'startTime' | 'endDate' | 'endTime'>,
) {
  return {
    start: { date: values.startDate, time: values.startTime || '00:00' },
    end:
      values.endTime === ''
        ? { date: addDays(values.endDate, 1), time: '00:00' }
        : { date: values.endDate, time: values.endTime },
  } as const;
}
