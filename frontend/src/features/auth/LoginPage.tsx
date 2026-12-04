import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router';
import { z } from 'zod';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { CheckboxField } from '@/shared/ui/CheckboxField';
import { Form } from '@/shared/ui/Form';
import { Page } from '@/shared/ui/Page';
import { TextField } from '@/shared/ui/TextField';
import { useCurrentUser, useLogin } from './api';
import { homePathFor, safeReturnUrl } from './roles';

const loginSchema = z.object({
  email: z.string().trim().min(1, { error: 'Email.Required' }),
  password: z.string().min(1, { error: 'Auth.PasswordRequired' }),
  rememberMe: z.boolean(),
});

type LoginValues = z.infer<typeof loginSchema>;

export default function LoginPage() {
  const { t } = useTranslation('auth');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const returnUrl = safeReturnUrl(searchParams.get('returnUrl'));
  const { data: currentUser } = useCurrentUser();
  const login = useLogin();
  const [formError, setFormError] = useState<unknown>();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<LoginValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '', rememberMe: false },
  });

  if (currentUser && !login.isPending) {
    return <Navigate to={returnUrl ?? homePathFor(currentUser)} replace />;
  }

  const onSubmit = handleSubmit((values) => {
    setFormError(undefined);
    login.mutate(values, {
      onSuccess: (user) => {
        if (user) {
          void navigate(returnUrl ?? homePathFor(user), { replace: true });
        }
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['email', 'password'])) {
          setFormError(error);
        }
      },
    });
  });

  return (
    <Page title={t('login.title')}>
      <Form onSubmit={(event) => void onSubmit(event)} aria-label={t('login.title')}>
        {formError !== undefined && <Alert tone="error">{errorMessage(formError)}</Alert>}
        <TextField
          label={t('fields.email')}
          type="email"
          inputMode="email"
          autoComplete="email"
          error={errors.email?.message && translateCode(errors.email.message)}
          {...register('email')}
        />
        <TextField
          label={t('fields.password')}
          type="password"
          autoComplete="current-password"
          error={errors.password?.message && translateCode(errors.password.message)}
          {...register('password')}
        />
        <CheckboxField label={t('login.rememberMe')} {...register('rememberMe')} />
        <Button type="submit" disabled={login.isPending}>
          {login.isPending ? t('login.submitting') : t('login.submit')}
        </Button>
        <Link to={routePaths.forgotPassword}>{t('login.forgotPassword')}</Link>
      </Form>
    </Page>
  );
}
