import { useTranslation } from 'react-i18next';
import { Outlet } from 'react-router';
import { LogoutButton } from '@/features/auth';
import { usePublicSettings } from '@/features/settings';
import { AppShell } from '@/shared/ui/AppShell';
import {
  CalendarIcon,
  HouseIcon,
  PackageIcon,
  ShoppingBagIcon,
  UserRoundIcon,
} from '@/shared/ui/icons';
import { LanguageSwitcher } from '@/shared/ui/LanguageSwitcher';
import { routePaths } from '@/shared/routing/routePaths';

export function ClientLayout() {
  const { t } = useTranslation();
  const { data: publicSettings } = usePublicSettings();
  return (
    <AppShell
      area="client"
      appName={publicSettings?.practiceName ?? t('appName')}
      homeHref={routePaths.clientHome}
      navLabel={t('nav.label')}
      navItems={[
        {
          to: routePaths.clientHome,
          label: t('nav.home'),
          icon: HouseIcon,
          end: true,
          primary: true,
        },
        {
          to: routePaths.clientAppointments,
          label: t('nav.appointments'),
          icon: CalendarIcon,
          primary: true,
        },
        // The shop is hidden while online payments are disabled (docs/frontend.md §6).
        ...(publicSettings?.onlinePaymentsEnabled
          ? [
              {
                to: routePaths.clientShop,
                label: t('nav.shop'),
                icon: ShoppingBagIcon,
                primary: true,
              },
            ]
          : []),
        {
          to: routePaths.clientPackages,
          label: t('nav.packages'),
          icon: PackageIcon,
          primary: true,
        },
        { to: routePaths.clientProfile, label: t('nav.profile'), icon: UserRoundIcon },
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
