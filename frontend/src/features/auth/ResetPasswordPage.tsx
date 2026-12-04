import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { z } from 'zod';
import { ApiError } from '@/shared/api/ApiError';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { Page } from '@/shared/ui/Page';
import { TextField } from '@/shared/ui/TextField';
import { useResetPassword } from './api';

// Mirrors the backend Identity rule (docs/auth.md §1); the server stays authoritative.
const MIN_PASSWORD_LENGTH = 10;

const resetSchema = z
  .object({
    newPassword: z
      .string()
      .min(1, { error: 'Auth.NewPasswordRequired' })
      .min(MIN_PASSWORD_LENGTH, { error: 'Auth.PasswordTooShort' }),
    confirmPassword: z.string(),
  })
  .refine((values) => values.newPassword === values.confirmPassword, {
    error: 'Auth.PasswordsDoNotMatch',
    path: ['confirmPassword'],
  });

type ResetValues = z.infer<typeof resetSchema>;

function isInvalidLink(error: unknown): boolean {
  return (
    error instanceof ApiError &&
    error.status === 400 &&
    (error.errors.token !== undefined || error.errors.email !== undefined)
  );
}

export default function ResetPasswordPage() {
  const { t } = useTranslation('auth');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const [searchParams] = useSearchParams();
  const email = searchParams.get('email') ?? '';
  const token = searchParams.get('token') ?? '';
  const reset = useResetPassword();
  const [formError, setFormError] = useState<unknown>();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<ResetValues>({
    resolver: zodResolver(resetSchema),
    defaultValues: { newPassword: '', confirmPassword: '' },
  });

  if (email === '' || token === '' || isInvalidLink(formError)) {
    return (
      <Page title={t('reset.title')}>
        <Alert tone="error">{t('reset.invalidLink')}</Alert>
        <p>
          <Link to={routePaths.forgotPassword}>{t('reset.requestNewLink')}</Link>
        </p>
      </Page>
    );
  }

  if (reset.isSuccess) {
    return (
      <Page title={t('reset.title')}>
        <Alert tone="info">{t('reset.done')}</Alert>
        <p>
          <Link to={routePaths.login}>{t('backToLogin')}</Link>
        </p>
      </Page>
    );
  }

  const onSubmit = handleSubmit((values) => {
    setFormError(undefined);
    reset.mutate(
      { email, token, newPassword: values.newPassword },
      {
        onError: (error) => {
          if (isInvalidLink(error) || !applyServerErrors(error, setError, ['newPassword'])) {
            setFormError(error);
          }
        },
      },
    );
  });

  return (
    <Page title={t('reset.title')}>
      <p>{t('reset.intro', { email })}</p>
      <Form onSubmit={(event) => void onSubmit(event)} aria-label={t('reset.title')}>
        {formError !== undefined && <Alert tone="error">{errorMessage(formError)}</Alert>}
        <TextField
          label={t('fields.newPassword')}
          type="password"
          autoComplete="new-password"
          hint={t('reset.passwordHint', { count: MIN_PASSWORD_LENGTH })}
          error={errors.newPassword?.message && translateCode(errors.newPassword.message)}
          {...register('newPassword')}
        />
        <TextField
          label={t('fields.confirmPassword')}
          type="password"
          autoComplete="new-password"
          error={errors.confirmPassword?.message && translateCode(errors.confirmPassword.message)}
          {...register('confirmPassword')}
        />
        <Button type="submit" disabled={reset.isPending}>
          {t('reset.submit')}
        </Button>
      </Form>
    </Page>
  );
}
