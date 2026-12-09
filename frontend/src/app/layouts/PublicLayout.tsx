import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { usePublicSettings } from '@/features/settings';
import { AppShell } from '@/shared/ui/AppShell';
import { LanguageSwitcher } from '@/shared/ui/LanguageSwitcher';
import { routePaths } from '@/shared/routing/routePaths';

export function PublicLayout() {
  const { t } = useTranslation();
  const { data: publicSettings } = usePublicSettings();
  return (
    <AppShell
      area="public"
      appName={publicSettings?.practiceName ?? t('appName')}
      homeHref={routePaths.home}
      navLabel={t('nav.label')}
      navItems={[]}
      actions={<LanguageSwitcher />}
    >
      <Outlet />
    </AppShell>
  );
}
