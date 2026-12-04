import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useSearchParams } from 'react-router';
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
import { useAcceptInvitation } from './api';
import { homePathFor } from './roles';

// Mirrors the backend Identity rule (docs/auth.md §1); the server stays authoritative.
const MIN_PASSWORD_LENGTH = 10;

const invitationSchema = z
  .object({
    password: z
      .string()
      .min(1, { error: 'Auth.PasswordRequired' })
      .min(MIN_PASSWORD_LENGTH, { error: 'Auth.PasswordTooShort' }),
    confirmPassword: z.string(),
  })
  .refine((values) => values.password === values.confirmPassword, {
    error: 'Auth.PasswordsDoNotMatch',
    path: ['confirmPassword'],
  });

type InvitationValues = z.infer<typeof invitationSchema>;

const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function isInvalidLink(error: unknown): boolean {
  return error instanceof ApiError && error.status === 400 && error.errors.token !== undefined;
}

/** Linked from the invitation email: the client chooses a password, which activates the account and signs in. */
export default function InvitationPage() {
  const { t } = useTranslation('auth');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const userId = searchParams.get('userId') ?? '';
  const token = searchParams.get('token') ?? '';
  const accept = useAcceptInvitation();
  const [formError, setFormError] = useState<unknown>();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<InvitationValues>({
    resolver: zodResolver(invitationSchema),
    defaultValues: { password: '', confirmPassword: '' },
  });

  if (!guidPattern.test(userId) || token === '' || isInvalidLink(formError)) {
    return (
      <Page title={t('invitation.title')}>
        <Alert tone="error">{t('invitation.invalidLink')}</Alert>
        <p>
          <Link to={routePaths.login}>{t('invitation.alreadyActivated')}</Link>
        </p>
      </Page>
    );
  }

  const onSubmit = handleSubmit(async (values) => {
    setFormError(undefined);
    try {
      const user = await accept.mutateAsync({ userId, token, password: values.password });
      await navigate(user ? homePathFor(user) : routePaths.login, { replace: true });
    } catch (error) {
      if (isInvalidLink(error) || !applyServerErrors(error, setError, ['password'])) {
        setFormError(error);
      }
    }
  });

  return (
    <Page title={t('invitation.title')}>
      <p>{t('invitation.intro')}</p>
      <Form onSubmit={(event) => void onSubmit(event)} aria-label={t('invitation.title')}>
        {formError !== undefined && <Alert tone="error">{errorMessage(formError)}</Alert>}
        <TextField
          label={t('fields.choosePassword')}
          type="password"
          autoComplete="new-password"
          hint={t('reset.passwordHint', { count: MIN_PASSWORD_LENGTH })}
          error={errors.password?.message && translateCode(errors.password.message)}
          {...register('password')}
        />
        <TextField
          label={t('fields.confirmChosenPassword')}
          type="password"
          autoComplete="new-password"
          error={errors.confirmPassword?.message && translateCode(errors.confirmPassword.message)}
          {...register('confirmPassword')}
        />
        <Button type="submit" disabled={accept.isPending}>
          {accept.isPending ? t('invitation.submitting') : t('invitation.submit')}
        </Button>
      </Form>
    </Page>
  );
}
