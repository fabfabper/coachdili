import { zodResolver } from '@hookform/resolvers/zod';
import { useMemo } from 'react';
import { useForm, type Path } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { ApiError } from '@/shared/api/ApiError';
import { useErrorCodeMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { Button } from '@/shared/ui/Button';
import { CheckboxField } from '@/shared/ui/CheckboxField';
import { Form } from '@/shared/ui/Form';
import { FormSection } from '@/shared/ui/FormSection';
import { SelectField } from '@/shared/ui/SelectField';
import { TextField } from '@/shared/ui/TextField';
import { useUpdatePracticeSettings, type PracticeSettings } from './api';
import {
  currencies,
  languages,
  limits,
  settingsFields,
  settingsSchema,
  slotGranularities,
  type SettingsFormValues,
} from './settingsSchema';

export type SaveOutcome =
  { kind: 'saved' } | { kind: 'conflict' } | { kind: 'error'; error: unknown };

interface SettingsFormProps {
  settings: PracticeSettings;
  onOutcome: (outcome: SaveOutcome | undefined) => void;
}

function toFormValues(settings: PracticeSettings): SettingsFormValues {
  return {
    practice: {
      ...settings.practice,
      contactEmail: settings.practice.contactEmail ?? '',
      currency: settings.practice.currency as SettingsFormValues['practice']['currency'],
      defaultLanguage: settings.practice
        .defaultLanguage as SettingsFormValues['practice']['defaultLanguage'],
    },
    scheduling: {
      ...settings.scheduling,
      slotGranularityMinutes: String(
        settings.scheduling.slotGranularityMinutes,
      ) as SettingsFormValues['scheduling']['slotGranularityMinutes'],
    },
    payments: settings.payments,
    notifications: {
      notifyTrainerOnClientBooking: settings.notifications.notifyTrainerOnClientBooking,
    },
  };
}

/** IANA time zones known to the browser, plus the stored one if the browser does not list it. */
function timeZoneOptions(current: string) {
  const zones = new Set(Intl.supportedValuesOf('timeZone'));
  zones.add(current);
  return [...zones].sort().map((zone) => ({ value: zone, label: zone.replaceAll('_', ' ') }));
}

const numberInput = { type: 'number', inputMode: 'numeric' } as const;

/** Edits all practice settings. Remount it (key = version) to start from freshly loaded values. */
export function SettingsForm({ settings, onOutcome }: SettingsFormProps) {
  const { t } = useTranslation('settings');
  const translateCode = useErrorCodeMessage();
  const update = useUpdatePracticeSettings();
  const timeZones = useMemo(() => timeZoneOptions(settings.practice.timeZone), [settings]);
  const { register, handleSubmit, setError, setFocus, getFieldState, formState } =
    useForm<SettingsFormValues>({
      resolver: zodResolver(settingsSchema),
      defaultValues: toFormValues(settings),
    });

  const errorFor = (path: Path<SettingsFormValues>) => {
    const message = getFieldState(path, formState).error?.message;
    return message ? translateCode(message) : undefined;
  };

  const onSubmit = handleSubmit(async (values) => {
    onOutcome(undefined);
    try {
      // mutateAsync, not mutate(): saving changes the version, which remounts this form, and mutate() callbacks
      // are dropped once their component unmounts.
      await update.mutateAsync({
        version: settings.version,
        practice: {
          ...values.practice,
          contactEmail: values.practice.contactEmail === '' ? null : values.practice.contactEmail,
        },
        scheduling: {
          ...values.scheduling,
          slotGranularityMinutes: Number(values.scheduling.slotGranularityMinutes),
        },
        payments: values.payments,
        notifications: {
          ...values.notifications,
          // Not editable yet (reminders follow later); keep the stored value.
          reminderHoursBefore: settings.notifications.reminderHoursBefore,
        },
      });
      onOutcome({ kind: 'saved' });
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        onOutcome({ kind: 'conflict' });
        return;
      }
      if (applyServerErrors(error, setError, settingsFields)) {
        const first = settingsFields.find(
          (field) => error instanceof ApiError && error.errors[field],
        );
        if (first) {
          setFocus(first);
        }
        return;
      }
      onOutcome({ kind: 'error', error });
    }
  });

  const range = (key: keyof typeof limits) => {
    const limit = limits[key];
    return 'min' in limit ? { min: limit.min, max: limit.max } : { max: limit.max };
  };

  return (
    <Form id="settings-form" onSubmit={(event) => void onSubmit(event)} aria-label={t('title')}>
      <FormSection legend={t('sections.practice')}>
        <TextField
          label={t('practice.name.label')}
          hint={t('practice.name.help')}
          autoComplete="organization"
          maxLength={limits.name.max}
          error={errorFor('practice.name')}
          {...register('practice.name')}
        />
        <TextField
          label={t('practice.contactEmail.label')}
          hint={t('practice.contactEmail.help')}
          type="email"
          inputMode="email"
          autoComplete="email"
          error={errorFor('practice.contactEmail')}
          {...register('practice.contactEmail')}
        />
        <SelectField
          label={t('practice.timeZone.label')}
          hint={t('practice.timeZone.help')}
          options={timeZones}
          error={errorFor('practice.timeZone')}
          {...register('practice.timeZone')}
        />
        <SelectField
          label={t('practice.currency.label')}
          hint={
            settings.currencyLocked ? t('practice.currency.locked') : t('practice.currency.help')
          }
          options={currencies.map((code) => ({ value: code, label: code }))}
          disabled={settings.currencyLocked}
          error={errorFor('practice.currency')}
          {...register('practice.currency')}
        />
        <SelectField
          label={t('practice.defaultLanguage.label')}
          hint={t('practice.defaultLanguage.help')}
          options={languages.map((code) => ({ value: code, label: t(`languages.${code}`) }))}
          error={errorFor('practice.defaultLanguage')}
          {...register('practice.defaultLanguage')}
        />
      </FormSection>

      <FormSection legend={t('sections.scheduling')}>
        <TextField
          label={t('scheduling.cancellationDeadlineHours.label')}
          hint={t('scheduling.cancellationDeadlineHours.help', range('cancellationDeadlineHours'))}
          {...numberInput}
          {...range('cancellationDeadlineHours')}
          error={errorFor('scheduling.cancellationDeadlineHours')}
          {...register('scheduling.cancellationDeadlineHours', { valueAsNumber: true })}
        />
        <TextField
          label={t('scheduling.minBookingLeadTimeHours.label')}
          hint={t('scheduling.minBookingLeadTimeHours.help', range('minBookingLeadTimeHours'))}
          {...numberInput}
          {...range('minBookingLeadTimeHours')}
          error={errorFor('scheduling.minBookingLeadTimeHours')}
          {...register('scheduling.minBookingLeadTimeHours', { valueAsNumber: true })}
        />
        <TextField
          label={t('scheduling.maxBookingHorizonDays.label')}
          hint={t('scheduling.maxBookingHorizonDays.help', range('maxBookingHorizonDays'))}
          {...numberInput}
          {...range('maxBookingHorizonDays')}
          error={errorFor('scheduling.maxBookingHorizonDays')}
          {...register('scheduling.maxBookingHorizonDays', { valueAsNumber: true })}
        />
        <TextField
          label={t('scheduling.bufferMinutes.label')}
          hint={t('scheduling.bufferMinutes.help', range('bufferMinutes'))}
          {...numberInput}
          {...range('bufferMinutes')}
          step={limits.bufferMinutes.step}
          error={errorFor('scheduling.bufferMinutes')}
          {...register('scheduling.bufferMinutes', { valueAsNumber: true })}
        />
        <SelectField
          label={t('scheduling.slotGranularityMinutes.label')}
          hint={t('scheduling.slotGranularityMinutes.help')}
          options={slotGranularities.map((minutes) => ({
            value: minutes,
            label: t('scheduling.slotGranularityMinutes.option', { minutes }),
          }))}
          error={errorFor('scheduling.slotGranularityMinutes')}
          {...register('scheduling.slotGranularityMinutes')}
        />
        <TextField
          label={t('scheduling.maxOpenBookingsPerClient.label')}
          hint={t('scheduling.maxOpenBookingsPerClient.help', range('maxOpenBookingsPerClient'))}
          {...numberInput}
          {...range('maxOpenBookingsPerClient')}
          error={errorFor('scheduling.maxOpenBookingsPerClient')}
          {...register('scheduling.maxOpenBookingsPerClient', { valueAsNumber: true })}
        />
        <CheckboxField
          label={t('scheduling.clientSelfBookingEnabled.label')}
          hint={t('scheduling.clientSelfBookingEnabled.help')}
          {...register('scheduling.clientSelfBookingEnabled')}
        />
      </FormSection>

      <FormSection legend={t('sections.payments')}>
        <CheckboxField
          label={t('payments.onlinePaymentsEnabled.label')}
          hint={t('payments.onlinePaymentsEnabled.help')}
          {...register('payments.onlinePaymentsEnabled')}
        />
        <TextField
          label={t('payments.checkoutTimeoutMinutes.label')}
          hint={t('payments.checkoutTimeoutMinutes.help', range('checkoutTimeoutMinutes'))}
          {...numberInput}
          {...range('checkoutTimeoutMinutes')}
          error={errorFor('payments.checkoutTimeoutMinutes')}
          {...register('payments.checkoutTimeoutMinutes', { valueAsNumber: true })}
        />
      </FormSection>

      <FormSection legend={t('sections.notifications')}>
        <CheckboxField
          label={t('notifications.notifyTrainerOnClientBooking.label')}
          hint={t('notifications.notifyTrainerOnClientBooking.help')}
          {...register('notifications.notifyTrainerOnClientBooking')}
        />
      </FormSection>

      <Button type="submit" disabled={update.isPending}>
        {update.isPending ? t('saving') : t('save')}
      </Button>
    </Form>
  );
}
