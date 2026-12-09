import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDateTime, formatTime } from '@/shared/lib/format';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { MY_APPOINTMENTS_PAGE_SIZE, useMyAppointments, type MyAppointment } from './api';
import { hasStarted, inactiveStatuses } from './appointmentRules';
import { AppointmentStatusBadge } from './AppointmentStatusBadge';
import { CancelMyAppointmentDialog } from './CancelMyAppointmentDialog';
import styles from './Appointments.module.css';

function parsePage(value: string | null): number {
  const page = Number(value);
  return Number.isInteger(page) && page > 0 ? page : 1;
}

/** Client: own appointments, upcoming or past (tab and page in the URL), with cancellation. */
export function MyAppointmentsList({ timeZone }: { timeZone: string }) {
  const { t, i18n } = useTranslation('appointments');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const [searchParams, setSearchParams] = useSearchParams();
  const past = searchParams.get('past') === '1';
  const page = parsePage(searchParams.get('page'));
  const appointments = useMyAppointments(!past, page);
  const [cancelling, setCancelling] = useState<MyAppointment>();
  const [now] = useState(() => Date.now());
  const [notice, setNotice] = useState<'cancel' | 'lateCancel'>();

  const show = (changes: { past?: boolean; page?: number }) => {
    const next = { past, page: 1, ...changes };
    const params = new URLSearchParams();
    if (next.past) params.set('past', '1');
    if (next.page > 1) params.set('page', String(next.page));
    setNotice(undefined);
    setSearchParams(params);
  };
  const format = (iso: string) => formatDateTime(iso, i18n.language, timeZone);
  const totalPages = appointments.data
    ? Math.max(1, Math.ceil(appointments.data.totalCount / MY_APPOINTMENTS_PAGE_SIZE))
    : 1;

  return (
    <>
      <div className={styles.segmented} role="group" aria-label={t('mine.show')}>
        {([false, true] as const).map((option) => (
          <Button
            key={String(option)}
            variant={past === option ? 'primary' : 'secondary'}
            aria-pressed={past === option}
            onClick={() => {
              show({ past: option });
            }}
          >
            {option ? t('mine.past') : t('mine.upcoming')}
          </Button>
        ))}
      </div>

      {notice && <Alert tone="info">{t(`mine.notice.${notice}`)}</Alert>}

      {appointments.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : appointments.isError || appointments.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(appointments.error)}</Alert>
          <Button variant="secondary" onClick={() => void appointments.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : appointments.data.items.length === 0 ? (
        <p>{past ? t('mine.emptyPast') : t('mine.emptyUpcoming')}</p>
      ) : (
        <>
          <ul
            className={styles.list}
            aria-label={past ? t('mine.past') : t('mine.upcoming')}
            aria-busy={appointments.isPlaceholderData}
          >
            {appointments.data.items.map((appointment) => {
              const start = format(appointment.start);
              const canCancel = appointment.status === 'Scheduled' && !hasStarted(appointment, now);
              const freeUntil = Date.parse(appointment.freeCancellationUntil) > now;
              return (
                <li
                  key={appointment.id}
                  className={
                    inactiveStatuses.includes(appointment.status)
                      ? `${styles.card} ${styles.inactive}`
                      : styles.card
                  }
                >
                  <span className={styles.time}>
                    {t('timeRange', {
                      start,
                      end: formatTime(appointment.end, i18n.language, timeZone),
                    })}
                  </span>
                  <span className={styles.meta}>
                    {[appointment.packageName, appointment.location].filter(Boolean).join(' · ')}
                  </span>
                  <span className={styles.badges}>
                    <AppointmentStatusBadge status={appointment.status} />
                  </span>
                  {appointment.status === 'PendingPayment' &&
                    appointment.holdExpiresAt !== null && (
                      <span className={styles.meta}>
                        {t('mine.pendingPayment', { time: format(appointment.holdExpiresAt) })}
                      </span>
                    )}
                  {appointment.cancellationReason !== null && (
                    <span className={styles.meta}>
                      {t('mine.reason', { reason: appointment.cancellationReason })}
                    </span>
                  )}
                  {canCancel && (
                    <>
                      <span className={styles.meta}>
                        {freeUntil
                          ? t('mine.freeCancellationUntil', {
                              date: format(appointment.freeCancellationUntil),
                            })
                          : t('mine.lateCancellationOnly')}
                      </span>
                      <Button
                        variant="secondary"
                        aria-label={t('mine.cancelLabel', { date: start })}
                        onClick={() => {
                          setNotice(undefined);
                          setCancelling(appointment);
                        }}
                      >
                        {t('mine.cancelButton')}
                      </Button>
                    </>
                  )}
                </li>
              );
            })}
          </ul>
          {totalPages > 1 && (
            <nav className={styles.pagination} aria-label={t('toReview.pagination')}>
              <Button
                variant="secondary"
                disabled={page <= 1}
                onClick={() => {
                  show({ page: page - 1 });
                }}
              >
                {t('toReview.previous')}
              </Button>
              <span>{t('toReview.pageOf', { page, total: totalPages })}</span>
              <Button
                variant="secondary"
                disabled={page >= totalPages}
                onClick={() => {
                  show({ page: page + 1 });
                }}
              >
                {t('toReview.next')}
              </Button>
            </nav>
          )}
        </>
      )}

      {cancelling && (
        <CancelMyAppointmentDialog
          appointment={cancelling}
          timeZone={timeZone}
          onClose={() => {
            setCancelling(undefined);
          }}
          onCancelled={(late) => {
            setCancelling(undefined);
            setNotice(late ? 'lateCancel' : 'cancel');
          }}
        />
      )}
    </>
  );
}
