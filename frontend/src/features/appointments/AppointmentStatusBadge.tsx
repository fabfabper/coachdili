import { useTranslation } from 'react-i18next';
import { Badge } from '@/shared/ui/Badge';
import type { AppointmentStatus } from './api';
import { statusTone } from './appointmentRules';

export function AppointmentStatusBadge({ status }: { status: AppointmentStatus }) {
  const { t } = useTranslation('appointments');
  return <Badge tone={statusTone[status]}>{t(`status.${status}`)}</Badge>;
}
