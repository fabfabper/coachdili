import { useTranslation } from 'react-i18next';
import { usePublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { MyAppointmentsList } from './MyAppointmentsList';
import styles from './Appointments.module.css';

export default function MyAppointmentsPage() {
  const { t } = useTranslation('appointments');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const settings = usePublicSettings();

  return (
    <Page title={t('mine.title')}>
      {settings.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : settings.isError || settings.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(settings.error)}</Alert>
          <Button variant="secondary" onClick={() => void settings.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : (
        <div className={styles.days}>
          <p>{t('mine.deadlineHint', { count: settings.data.cancellationDeadlineHours })}</p>
          {settings.data.clientSelfBookingEnabled ? (
            <ButtonLink to={routePaths.clientBook}>{t('mine.book')}</ButtonLink>
          ) : (
            <p>{t('mine.bookingByTrainer')}</p>
          )}
          <MyAppointmentsList timeZone={settings.data.timeZone} />
        </div>
      )}
    </Page>
  );
}
