import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { LogoutButton } from '@/features/auth';
import { usePublicSettings } from '@/features/settings';
import { AppShell } from '@/shared/ui/AppShell';
import { LanguageSwitcher } from '@/shared/ui/LanguageSwitcher';
import { routePaths } from '@/shared/routing/routePaths';

export function TrainerLayout() {
  const { t } = useTranslation();
  const { data: publicSettings } = usePublicSettings();
  return (
    <AppShell
      appName={publicSettings?.practiceName ?? t('appName')}
      homeHref={routePaths.trainerHome}
      navLabel={t('nav.label')}
      navItems={[
        { to: routePaths.trainerHome, label: t('nav.trainerArea'), end: true },
        { to: routePaths.trainerCalendar, label: t('nav.calendar') },
        { to: routePaths.trainerClients, label: t('nav.clients') },
        { to: routePaths.trainerProducts, label: t('nav.products') },
        { to: routePaths.trainerOrders, label: t('nav.orders') },
        { to: routePaths.trainerAvailability, label: t('nav.availability') },
        { to: routePaths.trainerSettings, label: t('nav.settings') },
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
