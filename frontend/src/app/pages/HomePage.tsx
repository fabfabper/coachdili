import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { routePaths } from '@/shared/routing/routePaths';
import { Page } from '@/shared/ui/Page';

export default function HomePage() {
  const { t } = useTranslation();
  return (
    <Page title={t('home.title')}>
      <p>{t('home.intro')}</p>
      <Link to={routePaths.login}>{t('home.login')}</Link>
    </Page>
  );
}
