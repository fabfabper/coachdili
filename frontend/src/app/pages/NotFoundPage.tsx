import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { Page } from '@/shared/ui/Page';
import { routePaths } from '@/shared/routing/routePaths';

export default function NotFoundPage() {
  const { t } = useTranslation();
  return (
    <Page title={t('notFound.title')}>
      <p>{t('notFound.text')}</p>
      <Link to={routePaths.home}>{t('notFound.backHome')}</Link>
    </Page>
  );
}
