import { zodResolver } from '@hookform/resolvers/zod';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { z } from 'zod';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { Page } from '@/shared/ui/Page';
import { TextField } from '@/shared/ui/TextField';
import { useForgotPassword } from './api';

const forgotSchema = z.object({
  email: z.string().trim().min(1, { error: 'Email.Required' }),
});

type ForgotValues = z.infer<typeof forgotSchema>;

export default function ForgotPasswordPage() {
  const { t, i18n } = useTranslation('auth');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const forgot = useForgotPassword();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<ForgotValues>({ resolver: zodResolver(forgotSchema), defaultValues: { email: '' } });

  const onSubmit = handleSubmit((values) => {
    forgot.mutate(
      { email: values.email, language: i18n.resolvedLanguage ?? null },
      { onError: (error) => applyServerErrors(error, setError, ['email']) },
    );
  });

  if (forgot.isSuccess) {
    return (
      <Page title={t('forgot.title')}>
        <Alert tone="info">{t('forgot.sent')}</Alert>
        <p>
          <Link to={routePaths.login}>{t('backToLogin')}</Link>
        </p>
      </Page>
    );
  }

  const showFormError = forgot.isError && !errors.email;

  return (
    <Page title={t('forgot.title')}>
      <p>{t('forgot.intro')}</p>
      <Form onSubmit={(event) => void onSubmit(event)} aria-label={t('forgot.title')}>
        {showFormError && <Alert tone="error">{errorMessage(forgot.error)}</Alert>}
        <TextField
          label={t('fields.email')}
          type="email"
          inputMode="email"
          autoComplete="email"
          error={errors.email?.message && translateCode(errors.email.message)}
          {...register('email')}
        />
        <Button type="submit" disabled={forgot.isPending}>
          {t('forgot.submit')}
        </Button>
        <Link to={routePaths.login}>{t('backToLogin')}</Link>
      </Form>
    </Page>
  );
}
