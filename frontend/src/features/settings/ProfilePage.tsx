import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { z } from 'zod';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { isValidPhone, PHONE_MAX_LENGTH } from '@/shared/lib/phone';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { Page } from '@/shared/ui/Page';
import { SelectField } from '@/shared/ui/SelectField';
import { TextField } from '@/shared/ui/TextField';
import { useMyProfile, useUpdateMyProfile, type MyProfile } from './api';
import styles from './ProfilePage.module.css';
import { languages } from './settingsSchema';

const profileSchema = z.object({
  phone: z
    .string()
    .trim()
    .refine((value) => value === '' || isValidPhone(value), { error: 'Clients.PhoneInvalid' }),
  preferredLanguage: z.enum(languages, { error: 'Clients.LanguageInvalid' }),
});

type ProfileValues = z.infer<typeof profileSchema>;

/** Client: own contact data. Name and email are managed by the trainer. */
export default function ProfilePage() {
  const { t } = useTranslation('settings');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const profile = useMyProfile();

  if (profile.isPending) {
    return (
      <Page title={t('profile.title')}>
        <p role="status">{tCommon('loading')}</p>
      </Page>
    );
  }

  if (profile.isError || profile.data === undefined) {
    return (
      <Page title={t('profile.title')}>
        <Alert tone="error">{errorMessage(profile.error)}</Alert>
        <Button variant="secondary" onClick={() => void profile.refetch()}>
          {tCommon('retry')}
        </Button>
      </Page>
    );
  }

  return (
    <Page title={t('profile.title')}>
      <dl className={styles.details}>
        <dt>{t('profile.name')}</dt>
        <dd>
          {profile.data.firstName} {profile.data.lastName}
        </dd>
        <dt>{t('profile.email')}</dt>
        <dd>{profile.data.email}</dd>
      </dl>
      <p className={styles.hint}>{t('profile.managedByTrainer')}</p>
      <ProfileForm profile={profile.data} />
    </Page>
  );
}

function ProfileForm({ profile }: { profile: MyProfile }) {
  const { t, i18n } = useTranslation('settings');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const update = useUpdateMyProfile();
  const [outcome, setOutcome] = useState<{ saved: true } | { error: unknown }>();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<ProfileValues>({
    resolver: zodResolver(profileSchema),
    defaultValues: {
      phone: profile.phone ?? '',
      preferredLanguage: profile.preferredLanguage === 'en' ? 'en' : 'de',
    },
  });

  const errorFor = (field: keyof ProfileValues) => {
    const message = errors[field]?.message;
    return message ? translateCode(message) : undefined;
  };

  const onSubmit = handleSubmit(async (values) => {
    setOutcome(undefined);
    try {
      await update.mutateAsync({
        phone: values.phone === '' ? null : values.phone,
        preferredLanguage: values.preferredLanguage,
      });
      await i18n.changeLanguage(values.preferredLanguage);
      setOutcome({ saved: true });
    } catch (error) {
      if (!applyServerErrors(error, setError, ['phone', 'preferredLanguage'])) {
        setOutcome({ error });
      }
    }
  });

  return (
    <Form onSubmit={(event) => void onSubmit(event)} aria-label={t('profile.title')}>
      <TextField
        label={t('profile.phone')}
        hint={t('profile.phoneHelp')}
        type="tel"
        inputMode="tel"
        autoComplete="tel"
        maxLength={PHONE_MAX_LENGTH}
        error={errorFor('phone')}
        {...register('phone')}
      />
      <SelectField
        label={t('profile.preferredLanguage')}
        hint={t('profile.preferredLanguageHelp')}
        options={languages.map((code) => ({ value: code, label: t(`languages.${code}`) }))}
        error={errorFor('preferredLanguage')}
        {...register('preferredLanguage')}
      />
      {outcome && 'saved' in outcome && <Alert tone="info">{t('profile.saved')}</Alert>}
      {outcome && 'error' in outcome && <Alert tone="error">{errorMessage(outcome.error)}</Alert>}
      <Button type="submit" disabled={isSubmitting}>
        {isSubmitting ? t('saving') : t('profile.save')}
      </Button>
    </Form>
  );
}
