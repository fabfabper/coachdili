import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { Page } from '@/shared/ui/Page';
import { routePaths } from '@/shared/routing/routePaths';

/** Last-resort boundary for render and lazy-loading errors; deliberately free of layout and data dependencies. */
export function RouteErrorBoundary() {
  const { t } = useTranslation();
  return (
    <main>
      <Page title={t('routeError.title')}>
        <p>{t('routeError.text')}</p>
        <Link to={routePaths.home}>{t('routeError.backHome')}</Link>
      </Page>
    </main>
  );
}
