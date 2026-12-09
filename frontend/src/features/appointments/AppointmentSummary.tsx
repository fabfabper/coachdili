import { useTranslation } from 'react-i18next';
import { formatDateTime, formatTime } from '@/shared/lib/format';
import type { Appointment } from './api';
import { AppointmentStatusBadge } from './AppointmentStatusBadge';
import styles from './Appointments.module.css';

interface AppointmentSummaryProps {
  appointment: Appointment;
  timeZone: string;
  /** Show the date too (lists across days); the calendar shows it in the day heading. */
  withDate?: boolean;
}

/** Inline (phrasing) content only, so it can sit inside a button. */
export function AppointmentSummary({ appointment, timeZone, withDate }: AppointmentSummaryProps) {
  const { t, i18n } = useTranslation('appointments');
  const start = withDate
    ? formatDateTime(appointment.start, i18n.language, timeZone)
    : formatTime(appointment.start, i18n.language, timeZone);
  const end = formatTime(appointment.end, i18n.language, timeZone);
  const details = [appointment.packageName ?? t('withoutPackage'), appointment.location]
    .filter(Boolean)
    .join(' · ');

  return (
    <>
      <span className={styles.time}>{t('timeRange', { start, end })}</span>
      <span className={styles.name}>{appointment.clientName}</span>
      <span className={styles.meta}>{details}</span>
      <span className={styles.badges}>
        <AppointmentStatusBadge status={appointment.status} />
        {appointment.status === 'PendingPayment' && appointment.holdExpiresAt !== null && (
          <span className={styles.meta}>
            {t('holdUntil', {
              time: formatTime(appointment.holdExpiresAt, i18n.language, timeZone),
            })}
          </span>
        )}
      </span>
    </>
  );
}
