import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDateTime } from '@/shared/lib/format';
import { trainerClientPath } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { TO_REVIEW_PAGE_SIZE, useAppointmentAction, useAppointmentsToReview } from './api';
import styles from './Appointments.module.css';

/** Started, still scheduled appointments (oldest first) to mark completed or no-show. */
export function ToReviewList({ timeZone }: { timeZone: string }) {
  const { t, i18n } = useTranslation('appointments');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const [page, setPage] = useState(1);
  const appointments = useAppointmentsToReview(page);
  const action = useAppointmentAction();
  const [notice, setNotice] = useState<'complete' | 'noShow'>();

  if (appointments.isPending) {
    return <p role="status">{tCommon('loading')}</p>;
  }
  if (appointments.isError || appointments.data === undefined) {
    return (
      <>
        <Alert tone="error">{errorMessage(appointments.error)}</Alert>
        <Button variant="secondary" onClick={() => void appointments.refetch()}>
          {tCommon('retry')}
        </Button>
      </>
    );
  }

  const { items, totalCount } = appointments.data;
  const totalPages = Math.max(1, Math.ceil(totalCount / TO_REVIEW_PAGE_SIZE));
  if (page > totalPages) {
    // The last item of the last page was reviewed.
    setPage(totalPages);
  }

  return (
    <>
      {notice && <Alert tone="info">{t(`notice.${notice}`)}</Alert>}
      {action.isError && <Alert tone="error">{errorMessage(action.error)}</Alert>}
      {items.length === 0 ? (
        <p>{t('toReview.empty')}</p>
      ) : (
        <>
          <p role="status">{t('toReview.count', { count: totalCount })}</p>
          <ul
            className={styles.list}
            aria-label={t('toReview.title')}
            aria-busy={appointments.isPlaceholderData}
          >
            {items.map((appointment) => {
              const when = formatDateTime(appointment.start, i18n.language, timeZone);
              const label = `${appointment.clientName}, ${when}`;
              const run = (kind: 'complete' | 'noShow') => {
                setNotice(undefined);
                action.mutate(
                  { appointment, action: { kind } },
                  {
                    onSuccess: () => {
                      setNotice(kind);
                    },
                  },
                );
              };
              return (
                <li key={appointment.id} className={styles.card}>
                  <span className={styles.time}>{when}</span>
                  <Link to={trainerClientPath(appointment.clientId)}>{appointment.clientName}</Link>
                  <span className={styles.meta}>
                    {appointment.packageName ?? t('withoutPackage')}
                  </span>
                  <div className={styles.actions}>
                    <Button
                      disabled={action.isPending}
                      aria-label={t('toReview.completeLabel', { appointment: label })}
                      onClick={() => {
                        run('complete');
                      }}
                    >
                      {t('actions.complete')}
                    </Button>
                    <Button
                      variant="secondary"
                      disabled={action.isPending}
                      aria-label={t('toReview.noShowLabel', { appointment: label })}
                      onClick={() => {
                        run('noShow');
                      }}
                    >
                      {t('actions.noShow')}
                    </Button>
                  </div>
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
                  setPage(page - 1);
                }}
              >
                {t('toReview.previous')}
              </Button>
              <span>{t('toReview.pageOf', { page, total: totalPages })}</span>
              <Button
                variant="secondary"
                disabled={page >= totalPages}
                onClick={() => {
                  setPage(page + 1);
                }}
              >
                {t('toReview.next')}
              </Button>
            </nav>
          )}
        </>
      )}
    </>
  );
}
