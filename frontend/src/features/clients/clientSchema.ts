import { z } from 'zod';
import type { ClientDetails, UpdateClientRequest } from './api';

// Mirrors the Client rules in docs/domain.md §4.1 for immediate feedback; the API stays authoritative.
export const limits = {
  name: { max: 100 },
  phone: { max: 32 },
  trainerNotes: { max: 4000 },
} as const;

export const languages = ['de', 'en'] as const;

const phonePattern = /^\+?[0-9][0-9 ()\-/]*$/;

function isPhone(value: string) {
  const digits = value.replace(/\D/g, '').length;
  return (
    value.length <= limits.phone.max && phonePattern.test(value) && digits >= 5 && digits <= 15
  );
}

function name(required: string, tooLong: string) {
  return z.string().trim().min(1, { error: required }).max(limits.name.max, { error: tooLong });
}

export const clientSchema = z.object({
  firstName: name('Clients.FirstNameRequired', 'Clients.FirstNameTooLong'),
  lastName: name('Clients.LastNameRequired', 'Clients.LastNameTooLong'),
  email: z
    .string()
    .trim()
    .min(1, { error: 'Email.Required' })
    .pipe(z.email({ error: 'Email.Invalid' })),
  phone: z
    .string()
    .trim()
    .refine((value) => value === '' || isPhone(value), { error: 'Clients.PhoneInvalid' }),
  // `yyyy-MM-dd` from <input type="date"> or empty; the API checks the allowed range.
  dateOfBirth: z.union([z.literal(''), z.iso.date({ error: 'Clients.DateOfBirthInvalid' })]),
  preferredLanguage: z.enum(languages, { error: 'Clients.LanguageInvalid' }),
  trainerNotes: z.string().max(limits.trainerNotes.max, { error: 'Clients.TrainerNotesTooLong' }),
});

export type ClientFormValues = z.infer<typeof clientSchema>;

/** Server error keys that map onto form fields. */
export const clientFields = [
  'firstName',
  'lastName',
  'email',
  'phone',
  'dateOfBirth',
  'preferredLanguage',
  'trainerNotes',
] as const satisfies readonly (keyof ClientFormValues)[];

/** Conflicts (409) that belong to the email field. */
export const emailConflictCodes: readonly string[] = [
  'Clients.EmailAlreadyInUse',
  'Clients.EmailUsedByAnotherAccount',
];

export function toFormValues(client: ClientDetails): ClientFormValues {
  return {
    firstName: client.firstName,
    lastName: client.lastName,
    email: client.email,
    phone: client.phone ?? '',
    dateOfBirth: client.dateOfBirth ?? '',
    preferredLanguage: client.preferredLanguage === 'en' ? 'en' : 'de',
    trainerNotes: client.trainerNotes ?? '',
  };
}

export function emptyFormValues(language: string | undefined): ClientFormValues {
  return {
    firstName: '',
    lastName: '',
    email: '',
    phone: '',
    dateOfBirth: '',
    preferredLanguage: language === 'en' ? 'en' : 'de',
    trainerNotes: '',
  };
}

export function toRequest(values: ClientFormValues): UpdateClientRequest {
  return {
    ...values,
    phone: values.phone === '' ? null : values.phone,
    dateOfBirth: values.dateOfBirth === '' ? null : values.dateOfBirth,
    trainerNotes: values.trainerNotes.trim() === '' ? null : values.trainerNotes,
  };
}
