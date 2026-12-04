import { useTranslation } from 'react-i18next';
import { Badge } from '@/shared/ui/Badge';
import type { ClientStatus, InvitationStatus } from './api';
import styles from './Clients.module.css';

interface ClientBadgesProps {
  status: ClientStatus;
  invitationStatus: InvitationStatus;
}

/** Archived state and login state of a client. */
export function ClientBadges({ status, invitationStatus }: ClientBadgesProps) {
  const { t } = useTranslation('clients');
  return (
    <span className={styles.badges}>
      {status === 'Archived' && <Badge tone="muted">{t('status.Archived')}</Badge>}
      <Badge
        tone={
          invitationStatus === 'Accepted'
            ? 'success'
            : invitationStatus === 'Pending'
              ? 'warning'
              : 'neutral'
        }
      >
        {t(`invitation.${invitationStatus}`)}
      </Badge>
    </span>
  );
}
