import { z } from 'zod';
import type { Product, ProductKind, UpdateProductRequest } from './api';

// Mirrors the Product rules in docs/domain.md §4.2 for immediate feedback; the API stays authoritative.
export const limits = {
  name: { max: 100 },
  description: { max: 1000 },
  packageSessions: { min: 2, max: 100 },
  duration: { min: 15, max: 240, step: 15 },
  price: { max: 999_999.99 },
  validityDays: { min: 1, max: 3650 },
  sortOrder: { min: 0, max: 9999 },
} as const;

export const kinds = ['Package', 'SingleSession'] as const satisfies readonly ProductKind[];

/** UI suggestion for a new product's validity (docs/domain.md §4.2, default). */
export const suggestedValidityDays: Record<ProductKind, number> = {
  Package: 180,
  SingleSession: 90,
};

/** Empty string for empty inputs, otherwise the number (<input type="number"> values are strings). */
const wholeNumber = (code: string) =>
  z
    .string()
    .trim()
    .refine((value) => /^\d+$/.test(value), { error: code })
    .transform(Number);

const hasAtMostTwoDecimals = (value: string) => /^\d+(?:[.,]\d{1,2})?$/.test(value);

/** A positive amount with at most two decimals; accepts `,` as decimal separator. */
export const amountSchema = (code: string, { allowZero = false } = {}) =>
  z
    .string()
    .trim()
    .refine(hasAtMostTwoDecimals, { error: code })
    .transform((value) => Number(value.replace(',', '.')))
    .refine((value) => (allowZero ? value >= 0 : value > 0) && value <= limits.price.max, {
      error: code,
    });

export const productSchema = z
  .object({
    kind: z.enum(kinds, { error: 'Packages.KindInvalid' }),
    name: z
      .string()
      .trim()
      .min(1, { error: 'Packages.NameRequired' })
      .max(limits.name.max, { error: 'Packages.NameTooLong' }),
    description: z.string().max(limits.description.max, { error: 'Packages.DescriptionTooLong' }),
    sessionCount: wholeNumber('Packages.SessionCountInvalid'),
    sessionDurationMinutes: wholeNumber('Packages.SessionDurationInvalid').refine(
      (minutes) =>
        minutes >= limits.duration.min &&
        minutes <= limits.duration.max &&
        minutes % limits.duration.step === 0,
      { error: 'Packages.SessionDurationInvalid' },
    ),
    price: amountSchema('Packages.PriceInvalid'),
    validityDays: z.union([
      z.literal('').transform(() => null),
      wholeNumber('Packages.ValidityDaysInvalid').refine(
        (days) => days >= limits.validityDays.min && days <= limits.validityDays.max,
        { error: 'Packages.ValidityDaysInvalid' },
      ),
    ]),
    isAvailableOnline: z.boolean(),
    sortOrder: wholeNumber('Packages.SortOrderInvalid').refine(
      (order) => order <= limits.sortOrder.max,
      { error: 'Packages.SortOrderInvalid' },
    ),
  })
  .superRefine((values, context) => {
    const valid =
      values.kind === 'SingleSession'
        ? values.sessionCount === 1
        : values.sessionCount >= limits.packageSessions.min &&
          values.sessionCount <= limits.packageSessions.max;
    if (!valid) {
      context.addIssue({
        code: 'custom',
        path: ['sessionCount'],
        message: 'Packages.SessionCountInvalid',
      });
    }
  });

export type ProductFormInput = z.input<typeof productSchema>;
export type ProductFormValues = z.output<typeof productSchema>;

/** Server error keys that map onto form fields. */
export const productFields = [
  'kind',
  'name',
  'description',
  'sessionCount',
  'sessionDurationMinutes',
  'price',
  'validityDays',
  'sortOrder',
] as const satisfies readonly (keyof ProductFormInput)[];

export function emptyProduct(kind: ProductKind = 'Package'): ProductFormInput {
  return {
    kind,
    name: '',
    description: '',
    sessionCount: kind === 'SingleSession' ? '1' : '10',
    sessionDurationMinutes: '60',
    price: '',
    validityDays: String(suggestedValidityDays[kind]),
    isAvailableOnline: true,
    sortOrder: '0',
  };
}

export function toFormInput(product: Product): ProductFormInput {
  return {
    kind: product.kind,
    name: product.name,
    description: product.description ?? '',
    sessionCount: String(product.sessionCount),
    sessionDurationMinutes: String(product.sessionDurationMinutes),
    price: product.price.amount.toFixed(2),
    validityDays: product.validityDays === null ? '' : String(product.validityDays),
    isAvailableOnline: product.isAvailableOnline,
    sortOrder: String(product.sortOrder),
  };
}

export function toUpdateRequest(values: ProductFormValues): UpdateProductRequest {
  return {
    name: values.name,
    description: values.description.trim() === '' ? null : values.description,
    sessionCount: values.sessionCount,
    sessionDurationMinutes: values.sessionDurationMinutes,
    price: values.price,
    validityDays: values.validityDays,
    isAvailableOnline: values.isAvailableOnline,
    sortOrder: values.sortOrder,
  };
}
