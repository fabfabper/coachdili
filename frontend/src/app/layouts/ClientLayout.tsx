import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { LogoutButton } from '@/features/auth';
import { AppShell } from '@/shared/ui/AppShell';
import { LanguageSwitcher } from '@/shared/ui/LanguageSwitcher';
import { routePaths } from '@/shared/routing/routePaths';

export function ClientLayout() {
  const { t } = useTranslation();
  return (
    <AppShell
      appName={t('appName')}
      homeHref={routePaths.clientHome}
      navLabel={t('nav.label')}
      navItems={[{ to: routePaths.clientHome, label: t('nav.clientArea'), end: true }]}
      actions={
        <>
          <LanguageSwitcher />
          <LogoutButton />
        </>
      }
    >
      <Outlet />
    </AppShell>
  );
}
