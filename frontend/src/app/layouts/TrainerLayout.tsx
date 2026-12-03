import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { AppShell } from '@/shared/ui/AppShell';
import { routePaths } from '../routePaths';

export function TrainerLayout() {
  const { t } = useTranslation();
  return (
    <AppShell
      appName={t('appName')}
      homeHref={routePaths.trainerHome}
      navLabel={t('nav.label')}
      navItems={[{ to: routePaths.trainerHome, label: t('nav.trainerArea'), end: true }]}
    >
      <Outlet />
    </AppShell>
  );
}
