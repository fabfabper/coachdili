import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, Outlet, useLocation } from 'react-router';
import { routePaths } from '@/shared/routing/routePaths';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { useCurrentUser } from './api';
import { hasRole, homePathFor, type Role } from './roles';

interface RequireRoleProps {
  requires: Role;
}

/**
 * Route guard for a role's area. UX only: the API authorizes every request itself.
 * Anonymous users go to the login page (and come back afterwards), users of another role to their own home.
 */
export function RequireRole({ requires }: RequireRoleProps) {
  const { t, i18n } = useTranslation();
  const errorMessage = useErrorMessage();
  const location = useLocation();
  const { data: user, error, isPending, refetch } = useCurrentUser();
  const preferredLanguage = user?.language;

  useEffect(() => {
    if (preferredLanguage && preferredLanguage !== i18n.resolvedLanguage) {
      void i18n.changeLanguage(preferredLanguage);
    }
  }, [preferredLanguage, i18n]);

  if (isPending) {
    return <p role="status">{t('loading')}</p>;
  }

  if (error) {
    return (
      <main>
        <Alert tone="error">{errorMessage(error)}</Alert>
        <Button variant="secondary" onClick={() => void refetch()}>
          {t('retry')}
        </Button>
      </main>
    );
  }

  if (user === null) {
    const returnUrl = encodeURIComponent(location.pathname + location.search);
    return <Navigate to={`${routePaths.login}?returnUrl=${returnUrl}`} replace />;
  }

  if (!hasRole(user, requires)) {
    return <Navigate to={homePathFor(user)} replace />;
  }

  return <Outlet />;
}
