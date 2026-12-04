import { useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { routePaths } from '@/shared/routing/routePaths';
import { Button } from '@/shared/ui/Button';
import { clearSession, useLogout } from './api';

export function LogoutButton() {
  const { t } = useTranslation('auth');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const logout = useLogout();

  return (
    <Button
      variant="secondary"
      disabled={logout.isPending}
      onClick={() => {
        // Even if the request fails (e.g. the session already expired), the user ends up signed out locally.
        logout.mutate(undefined, {
          onSettled: () => {
            // Leave the protected area first, so its guard does not redirect with a returnUrl.
            void Promise.resolve(navigate(routePaths.login, { replace: true })).then(() => {
              clearSession(queryClient);
            });
          },
        });
      }}
    >
      {t('logout')}
    </Button>
  );
}
