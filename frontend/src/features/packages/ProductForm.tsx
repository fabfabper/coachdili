import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm, useWatch } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { usePublicSettings } from '@/features/settings';
import { ApiError } from '@/shared/api/ApiError';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { CheckboxField } from '@/shared/ui/CheckboxField';
import { Form } from '@/shared/ui/Form';
import { FormSection } from '@/shared/ui/FormSection';
import { SelectField } from '@/shared/ui/SelectField';
import { TextAreaField } from '@/shared/ui/TextAreaField';
import { TextField } from '@/shared/ui/TextField';
import type { ProductKind } from './api';
import {
  kinds,
  limits,
  productFields,
  productSchema,
  suggestedValidityDays,
  type ProductFormInput,
  type ProductFormValues,
} from './productSchema';

interface ProductFormProps {
  defaultValues: ProductFormInput;
  /** The kind cannot be changed after creation. */
  kindLocked?: boolean;
  submitLabel: string;
  cancelHref: string;
  /** Saves the product; throw (ApiError) to show errors in the form. */
  onSubmit: (values: ProductFormValues) => Promise<void>;
}

/** Create/edit form for a product (package or single session). */
export function ProductForm({
  defaultValues,
  kindLocked = false,
  submitLabel,
  cancelHref,
  onSubmit,
}: ProductFormProps) {
  const { t } = useTranslation('packages');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const { data: publicSettings } = usePublicSettings();
  const [formError, setFormError] = useState<unknown>();
  const {
    register,
    handleSubmit,
    setError,
    setFocus,
    setValue,
    control,
    getFieldState,
    formState: { errors, isSubmitting },
  } = useForm<ProductFormInput, unknown, ProductFormValues>({
    resolver: zodResolver(productSchema),
    defaultValues,
  });
  const kind = useWatch({ control, name: 'kind' });

  const errorFor = (field: keyof ProductFormInput) => {
    const message = errors[field]?.message;
    return message ? translateCode(message) : undefined;
  };

  const kindField = register('kind', {
    onChange: (event: { target: { value: string } }) => {
      const next = event.target.value as ProductKind;
      setValue('sessionCount', next === 'SingleSession' ? '1' : '10');
      if (!getFieldState('validityDays').isDirty) {
        setValue('validityDays', String(suggestedValidityDays[next]));
      }
    },
  });

  const submit = handleSubmit(async (values) => {
    setFormError(undefined);
    try {
      await onSubmit(values);
    } catch (error) {
      if (error instanceof ApiError && error.code === 'Packages.NameAlreadyInUse') {
        setError('name', { type: 'server', message: error.code });
        setFocus('name');
        return;
      }
      if (applyServerErrors(error, setError, productFields)) {
        const first = productFields.find(
          (field) => error instanceof ApiError && error.errors[field],
        );
        if (first) {
          setFocus(first);
        }
        return;
      }
      setFormError(error);
    }
  });

  return (
    <Form onSubmit={(event) => void submit(event)} aria-label={submitLabel}>
      <FormSection legend={t('form.sections.product')}>
        <SelectField
          label={t('fields.kind')}
          hint={kindLocked ? t('form.kindLocked') : t('form.kindHelp')}
          disabled={kindLocked}
          options={kinds.map((value) => ({ value, label: t(`kind.${value}`) }))}
          error={errorFor('kind')}
          {...kindField}
        />
        <TextField
          label={t('fields.name')}
          hint={t('form.nameHelp')}
          autoComplete="off"
          maxLength={limits.name.max}
          error={errorFor('name')}
          {...register('name')}
        />
        <TextAreaField
          label={t('fields.description')}
          hint={t('form.descriptionHelp', { max: limits.description.max })}
          maxLength={limits.description.max}
          rows={3}
          error={errorFor('description')}
          {...register('description')}
        />
      </FormSection>

      <FormSection legend={t('form.sections.sessions')}>
        {kind === 'SingleSession' ? (
          <p>{t('form.singleSessionCount')}</p>
        ) : (
          <TextField
            label={t('fields.sessionCount')}
            hint={t('form.sessionCountHelp', limits.packageSessions)}
            type="number"
            inputMode="numeric"
            min={limits.packageSessions.min}
            max={limits.packageSessions.max}
            error={errorFor('sessionCount')}
            {...register('sessionCount')}
          />
        )}
        <TextField
          label={t('fields.sessionDurationMinutes')}
          hint={t('form.durationHelp', limits.duration)}
          type="number"
          inputMode="numeric"
          min={limits.duration.min}
          max={limits.duration.max}
          step={limits.duration.step}
          error={errorFor('sessionDurationMinutes')}
          {...register('sessionDurationMinutes')}
        />
        <TextField
          label={t('fields.validityDays')}
          hint={t('form.validityHelp', {
            min: limits.validityDays.min,
            max: limits.validityDays.max,
          })}
          type="number"
          inputMode="numeric"
          min={limits.validityDays.min}
          max={limits.validityDays.max}
          error={errorFor('validityDays')}
          {...register('validityDays')}
        />
      </FormSection>

      <FormSection legend={t('form.sections.sales')}>
        <TextField
          label={t('fields.price', { currency: publicSettings?.currency ?? '' })}
          hint={t('form.priceHelp')}
          inputMode="decimal"
          autoComplete="off"
          error={errorFor('price')}
          {...register('price')}
        />
        <CheckboxField
          label={t('fields.isAvailableOnline')}
          hint={t('form.onlineHelp')}
          {...register('isAvailableOnline')}
        />
        <TextField
          label={t('fields.sortOrder')}
          hint={t('form.sortOrderHelp', { max: limits.sortOrder.max })}
          type="number"
          inputMode="numeric"
          min={limits.sortOrder.min}
          max={limits.sortOrder.max}
          error={errorFor('sortOrder')}
          {...register('sortOrder')}
        />
      </FormSection>

      {formError !== undefined && <Alert tone="error">{errorMessage(formError)}</Alert>}

      <Button type="submit" disabled={isSubmitting}>
        {isSubmitting ? t('form.saving') : submitLabel}
      </Button>
      <ButtonLink to={cancelHref} variant="secondary">
        {t('form.cancel')}
      </ButtonLink>
    </Form>
  );
}
