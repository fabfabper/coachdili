import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { LogoutButton } from '@/features/auth';
import { usePublicSettings } from '@/features/settings';
import { AppShell } from '@/shared/ui/AppShell';
import {
  BoxIcon,
  CalendarDaysIcon,
  ClockIcon,
  LayoutDashboardIcon,
  ReceiptIcon,
  SettingsIcon,
  UsersRoundIcon,
} from '@/shared/ui/icons';
import { LanguageSwitcher } from '@/shared/ui/LanguageSwitcher';
import { routePaths } from '@/shared/routing/routePaths';

export function TrainerLayout() {
  const { t } = useTranslation();
  const { data: publicSettings } = usePublicSettings();
  return (
    <AppShell
      area="trainer"
      appName={publicSettings?.practiceName ?? t('appName')}
      homeHref={routePaths.trainerHome}
      navLabel={t('nav.label')}
      navItems={[
        {
          to: routePaths.trainerHome,
          label: t('nav.overview'),
          icon: LayoutDashboardIcon,
          end: true,
          primary: true,
        },
        {
          to: routePaths.trainerCalendar,
          label: t('nav.calendar'),
          icon: CalendarDaysIcon,
          primary: true,
        },
        {
          to: routePaths.trainerClients,
          label: t('nav.clients'),
          icon: UsersRoundIcon,
          primary: true,
        },
        { to: routePaths.trainerProducts, label: t('nav.products'), icon: BoxIcon, primary: true },
        { to: routePaths.trainerOrders, label: t('nav.orders'), icon: ReceiptIcon },
        { to: routePaths.trainerAvailability, label: t('nav.availability'), icon: ClockIcon },
        { to: routePaths.trainerSettings, label: t('nav.settings'), icon: SettingsIcon },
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
