import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { AppShell } from '@/shared/ui/AppShell';
import { LanguageSwitcher } from '@/shared/ui/LanguageSwitcher';
import { routePaths } from '@/shared/routing/routePaths';

export function PublicLayout() {
  const { t } = useTranslation();
  return (
    <AppShell
      appName={t('appName')}
      homeHref={routePaths.home}
      navLabel={t('nav.label')}
      navItems={[]}
      actions={<LanguageSwitcher />}
    >
      <Outlet />
    </AppShell>
  );
}
