import { useTranslation } from 'react-i18next';
import { Page } from '@/shared/ui/Page';

export default function HomePage() {
  const { t } = useTranslation();
  return (
    <Page title={t('home.title')}>
      <p>{t('home.intro')}</p>
    </Page>
  );
}
