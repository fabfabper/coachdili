import { useTranslation } from 'react-i18next';
import { usePublicSettings } from '@/features/settings';
import { routePaths } from '@/shared/routing/routePaths';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';

export default function ClientHomePage() {
  const { t } = useTranslation();
  const { data: publicSettings } = usePublicSettings();
  return (
    <Page title={t('clientHome.title')}>
      <p>{t('clientHome.intro')}</p>
      <ButtonLink to={routePaths.clientPackages}>{t('nav.myPackages')}</ButtonLink>
      {publicSettings?.onlinePaymentsEnabled && (
        <ButtonLink to={routePaths.clientShop} variant="secondary">
          {t('nav.shop')}
        </ButtonLink>
      )}
    </Page>
  );
}
