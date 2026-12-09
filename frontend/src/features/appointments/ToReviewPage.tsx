import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { usePublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Page } from '@/shared/ui/Page';
import { ToReviewList } from './ToReviewList';

export default function ToReviewPage() {
  const { t } = useTranslation('appointments');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const settings = usePublicSettings();

  return (
    <Page title={t('toReview.title')}>
      <p>{t('toReview.intro')}</p>
      <p>
        <Link to={routePaths.trainerCalendar}>{t('toReview.backToCalendar')}</Link>
      </p>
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
        <ToReviewList timeZone={settings.data.timeZone} />
      )}
    </Page>
  );
}
