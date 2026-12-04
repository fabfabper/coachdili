import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { LogoutButton } from '@/features/auth';
import { AppShell } from '@/shared/ui/AppShell';
import { LanguageSwitcher } from '@/shared/ui/LanguageSwitcher';
import { routePaths } from '@/shared/routing/routePaths';

export function TrainerLayout() {
  const { t } = useTranslation();
  return (
    <AppShell
      appName={t('appName')}
      homeHref={routePaths.trainerHome}
      navLabel={t('nav.label')}
      navItems={[{ to: routePaths.trainerHome, label: t('nav.trainerArea'), end: true }]}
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
