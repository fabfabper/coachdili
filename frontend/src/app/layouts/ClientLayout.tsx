import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { AppShell } from '@/shared/ui/AppShell';
import { routePaths } from '../routePaths';

export function ClientLayout() {
  const { t } = useTranslation();
  return (
    <AppShell
      appName={t('appName')}
      homeHref={routePaths.clientHome}
      navLabel={t('nav.label')}
      navItems={[{ to: routePaths.clientHome, label: t('nav.clientArea'), end: true }]}
    >
      <Outlet />
    </AppShell>
  );
}
