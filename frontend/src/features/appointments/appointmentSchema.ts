import { z } from 'zod';

/** Session durations the API accepts: 15–240 minutes in steps of 15 (docs/domain.md §4.6). */
export const DURATION_OPTIONS = Array.from({ length: 16 }, (_, index) => (index + 1) * 15);

const date = z.string().regex(/^\d{4}-\d{2}-\d{2}$/, { error: 'Common.Required' });
const time = z.string().regex(/^([01]\d|2[0-3]):[0-5]\d$/, { error: 'Common.Required' });

export const AUTO_PACKAGE = 'auto';
export const WITHOUT_PACKAGE = 'none';

export const createAppointmentSchema = z
  .object({
    clientId: z.string().min(1, { error: 'Common.Required' }),
    /** `auto` (soonest-expiring usable package), `none` (not covered) or a ClientPackage id. */
    packageChoice: z.string(),
    date,
    time,
    /** Ignored when a specific package is chosen (its session duration applies). */
    durationMinutes: z.string(),
    location: z.string().trim().max(200, { error: 'Appointments.LocationTooLong' }),
  })
  .superRefine((values, context) => {
    const specificPackage =
      values.packageChoice !== AUTO_PACKAGE && values.packageChoice !== WITHOUT_PACKAGE;
    if (!specificPackage && values.durationMinutes === '') {
      context.addIssue({ code: 'custom', path: ['durationMinutes'], message: 'Common.Required' });
    }
  });

export type CreateAppointmentFormValues = z.infer<typeof createAppointmentSchema>;

export const rescheduleSchema = z.object({ date, time });

export type RescheduleFormValues = z.infer<typeof rescheduleSchema>;

export const cancelSchema = z.object({
  reason: z.string().trim().max(500, { error: 'Appointments.ReasonTooLong' }),
});

export type CancelFormValues = z.infer<typeof cancelSchema>;
