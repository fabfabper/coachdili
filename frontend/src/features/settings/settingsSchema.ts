import { z } from 'zod';

// Mirrors docs/settings.md §3 for immediate feedback; the API stays authoritative.
export const limits = {
  name: { max: 100 },
  cancellationDeadlineHours: { min: 0, max: 168 },
  minBookingLeadTimeHours: { min: 0, max: 168 },
  maxBookingHorizonDays: { min: 1, max: 365 },
  bufferMinutes: { min: 0, max: 120, step: 5 },
  maxOpenBookingsPerClient: { min: 1, max: 50 },
  checkoutTimeoutMinutes: { min: 30, max: 120 },
} as const;

export const currencies = ['CHF', 'EUR', 'USD', 'GBP'] as const;
export const slotGranularities = ['15', '30', '60'] as const;
export const languages = ['de', 'en'] as const;

function wholeNumber({ min, max }: { min: number; max: number }) {
  return z
    .number({ error: 'Common.Required' })
    .int({ error: 'Settings.OutOfRange' })
    .min(min, { error: 'Settings.OutOfRange' })
    .max(max, { error: 'Settings.OutOfRange' });
}

export const settingsSchema = z.object({
  practice: z.object({
    name: z
      .string()
      .trim()
      .min(1, { error: 'Settings.NameRequired' })
      .max(limits.name.max, { error: 'Settings.NameTooLong' }),
    contactEmail: z.union([z.literal(''), z.email({ error: 'Email.Invalid' })]),
    timeZone: z.string().min(1, { error: 'Settings.TimeZoneInvalid' }),
    currency: z.enum(currencies, { error: 'Settings.CurrencyUnsupported' }),
    defaultLanguage: z.enum(languages, { error: 'Settings.LanguageInvalid' }),
  }),
  scheduling: z.object({
    cancellationDeadlineHours: wholeNumber(limits.cancellationDeadlineHours),
    minBookingLeadTimeHours: wholeNumber(limits.minBookingLeadTimeHours),
    maxBookingHorizonDays: wholeNumber(limits.maxBookingHorizonDays),
    bufferMinutes: wholeNumber(limits.bufferMinutes).multipleOf(limits.bufferMinutes.step, {
      error: 'Settings.BufferNotMultipleOfFive',
    }),
    slotGranularityMinutes: z.enum(slotGranularities, { error: 'Settings.SlotGranularityInvalid' }),
    maxOpenBookingsPerClient: wholeNumber(limits.maxOpenBookingsPerClient),
    clientSelfBookingEnabled: z.boolean(),
  }),
  payments: z.object({
    onlinePaymentsEnabled: z.boolean(),
    checkoutTimeoutMinutes: wholeNumber(limits.checkoutTimeoutMinutes),
  }),
  notifications: z.object({
    notifyTrainerOnClientBooking: z.boolean(),
  }),
});

export type SettingsFormValues = z.infer<typeof settingsSchema>;

/** Server error keys that map onto form fields (same paths as the API's validation errors). */
export const settingsFields = [
  'practice.name',
  'practice.contactEmail',
  'practice.timeZone',
  'practice.currency',
  'practice.defaultLanguage',
  'scheduling.cancellationDeadlineHours',
  'scheduling.minBookingLeadTimeHours',
  'scheduling.maxBookingHorizonDays',
  'scheduling.bufferMinutes',
  'scheduling.slotGranularityMinutes',
  'scheduling.maxOpenBookingsPerClient',
  'payments.checkoutTimeoutMinutes',
] as const satisfies readonly string[];
