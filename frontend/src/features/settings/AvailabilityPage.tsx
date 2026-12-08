import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Page } from '@/shared/ui/Page';
import { useAvailability, usePublicSettings } from './api';
import { TimeOffSection } from './TimeOffSection';
import { WeeklyHoursForm, type AvailabilitySaveOutcome } from './WeeklyHoursForm';
import styles from './Availability.module.css';

/** Trainer: weekly bookable hours and time off (docs/domain.md §4.7). */
export default function AvailabilityPage() {
  const { t } = useTranslation('settings');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const availability = useAvailability();
  const publicSettings = usePublicSettings();
  const [outcome, setOutcome] = useState<AvailabilitySaveOutcome>();

  if (availability.isPending || publicSettings.isPending) {
    return (
      <Page title={t('availability.title')}>
        <p role="status">{tCommon('loading')}</p>
      </Page>
    );
  }

  if (
    availability.isError ||
    publicSettings.isError ||
    availability.data === undefined ||
    publicSettings.data === undefined
  ) {
    return (
      <Page title={t('availability.title')}>
        <Alert tone="error">{errorMessage(availability.error ?? publicSettings.error)}</Alert>
        <Button
          variant="secondary"
          onClick={() => {
            void availability.refetch();
            void publicSettings.refetch();
          }}
        >
          {tCommon('retry')}
        </Button>
      </Page>
    );
  }

  const timeZone = publicSettings.data.timeZone;

  return (
    <Page title={t('availability.title')}>
      <section className={styles.section} aria-labelledby="weekly-hours-heading">
        <h2 id="weekly-hours-heading">{t('availability.weeklyTitle')}</h2>
        <p>{t('availability.intro', { timeZone })}</p>
        {/* A new version (after saving or reloading) starts the form from the stored values. */}
        <WeeklyHoursForm
          key={availability.data.version}
          availability={availability.data}
          onOutcome={setOutcome}
        />
        {outcome?.kind === 'saved' && <Alert tone="info">{t('availability.saved')}</Alert>}
        {outcome?.kind === 'error' && <Alert tone="error">{errorMessage(outcome.error)}</Alert>}
        {outcome?.kind === 'conflict' && (
          <>
            <Alert tone="error">{t('availability.conflict')}</Alert>
            <Button
              variant="secondary"
              onClick={() => {
                setOutcome(undefined);
                void availability.refetch();
              }}
            >
              {t('reload')}
            </Button>
          </>
        )}
      </section>
      <TimeOffSection timeZone={timeZone} />
    </Page>
  );
}
