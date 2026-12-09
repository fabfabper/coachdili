import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { LogoutButton } from '@/features/auth';
import { usePublicSettings } from '@/features/settings';
import { AppShell } from '@/shared/ui/AppShell';
import { LanguageSwitcher } from '@/shared/ui/LanguageSwitcher';
import { routePaths } from '@/shared/routing/routePaths';

export function ClientLayout() {
  const { t } = useTranslation();
  const { data: publicSettings } = usePublicSettings();
  return (
    <AppShell
      appName={publicSettings?.practiceName ?? t('appName')}
      homeHref={routePaths.clientHome}
      navLabel={t('nav.label')}
      navItems={[
        { to: routePaths.clientHome, label: t('nav.clientArea'), end: true },
        { to: routePaths.clientAppointments, label: t('nav.myAppointments') },
        // The shop is hidden while online payments are disabled (docs/frontend.md §6).
        ...(publicSettings?.onlinePaymentsEnabled
          ? [{ to: routePaths.clientShop, label: t('nav.shop') }]
          : []),
        { to: routePaths.clientPackages, label: t('nav.myPackages') },
        { to: routePaths.clientProfile, label: t('nav.profile') },
      ]}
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
