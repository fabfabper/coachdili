import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { usePublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { todayIn } from '@/shared/lib/format';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { PAYMENTS_PAGE_SIZE, useClientPayments } from './api';
import { PaymentCard } from './PaymentCard';
import { RecordPaymentForm } from './RecordPaymentForm';
import styles from './Payments.module.css';

interface ClientPaymentsSectionProps {
  clientId: string;
  /** Called after recording or voiding (e.g. to refresh the client's outstanding amount). */
  onChanged: () => void;
}

/** Client detail: payments (newest first) and recording a manual payment. */
export function ClientPaymentsSection({ clientId, onChanged }: ClientPaymentsSectionProps) {
  const { t } = useTranslation('payments');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const { data: publicSettings } = usePublicSettings();
  const [page, setPage] = useState(1);
  const payments = useClientPayments(clientId, page);
  const [recording, setRecording] = useState(false);
  const [recorded, setRecorded] = useState(false);
  const totalPages = payments.data
    ? Math.max(1, Math.ceil(payments.data.totalCount / PAYMENTS_PAGE_SIZE))
    : 1;

  return (
    <section className={styles.section} aria-labelledby="client-payments">
      <h2 id="client-payments">{t('list.title')}</h2>
      {recorded && <Alert tone="info">{t('record.done')}</Alert>}
      {recording && publicSettings ? (
        <RecordPaymentForm
          clientId={clientId}
          currency={publicSettings.currency}
          today={todayIn(publicSettings.timeZone)}
          onRecorded={() => {
            setRecording(false);
            setRecorded(true);
            setPage(1);
            onChanged();
          }}
          onCancel={() => {
            setRecording(false);
          }}
        />
      ) : (
        <div className={styles.actions}>
          <Button
            onClick={() => {
              setRecorded(false);
              setRecording(true);
            }}
          >
            {t('record.open')}
          </Button>
        </div>
      )}

      {payments.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : payments.isError || payments.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(payments.error)}</Alert>
          <Button variant="secondary" onClick={() => void payments.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : payments.data.items.length === 0 ? (
        <p>{t('list.empty')}</p>
      ) : (
        <>
          <ul className={styles.list} aria-busy={payments.isPlaceholderData}>
            {payments.data.items.map((payment) => (
              <li key={payment.id}>
                <PaymentCard payment={payment} onChanged={onChanged} />
              </li>
            ))}
          </ul>
          {totalPages > 1 && (
            <nav className={styles.pagination} aria-label={t('list.pagination')}>
              <Button
                variant="secondary"
                disabled={page <= 1}
                onClick={() => {
                  setPage(page - 1);
                }}
              >
                {t('list.previous')}
              </Button>
              <span>{t('list.pageOf', { page, total: totalPages })}</span>
              <Button
                variant="secondary"
                disabled={page >= totalPages}
                onClick={() => {
                  setPage(page + 1);
                }}
              >
                {t('list.next')}
              </Button>
            </nav>
          )}
        </>
      )}
    </section>
  );
}
