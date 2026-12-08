import { z } from 'zod';
import type { PaymentMethod } from './api';

// Mirrors the Payment rules in docs/domain.md §4.5; the API stays authoritative.
export const limits = {
  amount: { max: 999_999.99 },
  note: { max: 500 },
  voidReason: { max: 500 },
} as const;

/** Methods the trainer can record (Stripe payments are created by webhooks only). */
export const manualMethods = [
  'Cash',
  'BankTransfer',
  'Twint',
  'Card',
  'Other',
] as const satisfies readonly PaymentMethod[];

export const paymentSchema = z.object({
  amount: z
    .string()
    .trim()
    .refine((value) => /^\d+(?:[.,]\d{1,2})?$/.test(value), { error: 'Payments.AmountInvalid' })
    .transform((value) => Number(value.replace(',', '.')))
    .refine((value) => value > 0 && value <= limits.amount.max, {
      error: 'Payments.AmountInvalid',
    }),
  method: z.enum(manualMethods, { error: 'Payments.MethodInvalid' }),
  paidAt: z.iso.date({ error: 'Payments.PaidAtInvalid' }),
  clientPackageId: z.string().transform((value) => (value === '' ? null : value)),
  note: z
    .string()
    .max(limits.note.max, { error: 'Payments.NoteTooLong' })
    .transform((value) => (value.trim() === '' ? null : value)),
});

export type PaymentFormInput = z.input<typeof paymentSchema>;
export type PaymentFormValues = z.output<typeof paymentSchema>;

export const paymentFields = [
  'amount',
  'method',
  'paidAt',
  'clientPackageId',
  'note',
] as const satisfies readonly (keyof PaymentFormInput)[];
