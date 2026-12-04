import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { ApiError } from '@/shared/api/ApiError';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Form } from '@/shared/ui/Form';
import { FormSection } from '@/shared/ui/FormSection';
import { SelectField } from '@/shared/ui/SelectField';
import { TextAreaField } from '@/shared/ui/TextAreaField';
import { TextField } from '@/shared/ui/TextField';
import type { UpdateClientRequest } from './api';
import {
  clientFields,
  clientSchema,
  emailConflictCodes,
  languages,
  limits,
  toRequest,
  type ClientFormValues,
} from './clientSchema';

interface ClientFormProps {
  defaultValues: ClientFormValues;
  submitLabel: string;
  cancelHref: string;
  /** Saves the client; throw (ApiError) to show errors in the form. */
  onSubmit: (request: UpdateClientRequest) => Promise<void>;
}

/** Create/edit form for a client's master data. */
export function ClientForm({ defaultValues, submitLabel, cancelHref, onSubmit }: ClientFormProps) {
  const { t } = useTranslation('clients');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const [formError, setFormError] = useState<unknown>();
  const {
    register,
    handleSubmit,
    setError,
    setFocus,
    formState: { errors, isSubmitting },
  } = useForm<ClientFormValues>({ resolver: zodResolver(clientSchema), defaultValues });

  const errorFor = (field: keyof ClientFormValues) => {
    const message = errors[field]?.message;
    return message ? translateCode(message) : undefined;
  };

  const submit = handleSubmit(async (values) => {
    setFormError(undefined);
    try {
      await onSubmit(toRequest(values));
    } catch (error) {
      if (
        error instanceof ApiError &&
        error.status === 409 &&
        emailConflictCodes.includes(error.code)
      ) {
        setError('email', { type: 'server', message: error.code });
        setFocus('email');
        return;
      }
      if (applyServerErrors(error, setError, clientFields)) {
        const first = clientFields.find(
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
      <FormSection legend={t('form.sections.person')}>
        <TextField
          label={t('fields.firstName')}
          autoComplete="off"
          maxLength={limits.name.max}
          error={errorFor('firstName')}
          {...register('firstName')}
        />
        <TextField
          label={t('fields.lastName')}
          autoComplete="off"
          maxLength={limits.name.max}
          error={errorFor('lastName')}
          {...register('lastName')}
        />
        <TextField
          label={t('fields.dateOfBirth')}
          hint={t('form.optional')}
          type="date"
          error={errorFor('dateOfBirth')}
          {...register('dateOfBirth')}
        />
      </FormSection>

      <FormSection legend={t('form.sections.contact')}>
        <TextField
          label={t('fields.email')}
          hint={t('form.emailHelp')}
          type="email"
          inputMode="email"
          autoComplete="off"
          error={errorFor('email')}
          {...register('email')}
        />
        <TextField
          label={t('fields.phone')}
          hint={t('form.phoneHelp')}
          type="tel"
          inputMode="tel"
          autoComplete="off"
          maxLength={limits.phone.max}
          error={errorFor('phone')}
          {...register('phone')}
        />
        <SelectField
          label={t('fields.preferredLanguage')}
          hint={t('form.languageHelp')}
          options={languages.map((code) => ({ value: code, label: t(`languages.${code}`) }))}
          error={errorFor('preferredLanguage')}
          {...register('preferredLanguage')}
        />
      </FormSection>

      <FormSection legend={t('form.sections.notes')}>
        <TextAreaField
          label={t('fields.trainerNotes')}
          hint={t('form.trainerNotesHelp', { max: limits.trainerNotes.max })}
          maxLength={limits.trainerNotes.max}
          rows={5}
          error={errorFor('trainerNotes')}
          {...register('trainerNotes')}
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
