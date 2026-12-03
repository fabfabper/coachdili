import { useTranslation } from 'react-i18next';
import { Page } from '@/shared/ui/Page';

export default function ClientHomePage() {
  const { t } = useTranslation();
  return (
    <Page title={t('clientHome.title')}>
      <p>{t('clientHome.intro')}</p>
    </Page>
  );
}
