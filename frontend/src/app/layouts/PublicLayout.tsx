import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { AppShell } from '@/shared/ui/AppShell';
import { routePaths } from '../routePaths';

export function PublicLayout() {
  const { t } = useTranslation();
  return (
    <AppShell
      appName={t('appName')}
      homeHref={routePaths.home}
      navLabel={t('nav.label')}
      navItems={[]}
    >
      <Outlet />
    </AppShell>
  );
}
