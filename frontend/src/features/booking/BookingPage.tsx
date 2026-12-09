import { useTranslation } from 'react-i18next';
import { usePublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Page } from '@/shared/ui/Page';
import { Booking } from './Booking';

export default function BookingPage() {
  const { t } = useTranslation('booking');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const settings = usePublicSettings();

  return (
    <Page title={t('title')}>
      {settings.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : settings.isError || settings.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(settings.error)}</Alert>
          <Button variant="secondary" onClick={() => void settings.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : settings.data.clientSelfBookingEnabled ? (
        <Booking settings={settings.data} />
      ) : (
        <p>{t('disabled')}</p>
      )}
    </Page>
  );
}
