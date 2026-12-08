import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { ApiError } from '@/shared/api/ApiError';
import { formatDate, formatMoney } from '@/shared/lib/format';
import { Alert } from '@/shared/ui/Alert';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { TextField } from '@/shared/ui/TextField';
import { useVoidPayment, type Payment } from './api';
import { limits } from './paymentSchema';
import styles from './Payments.module.css';

interface PaymentCardProps {
  payment: Payment;
  onChanged: () => void;
}

/** One payment; manual payments can be voided with a reason (corrections = void + record again). */
export function PaymentCard({ payment, onChanged }: PaymentCardProps) {
  const { t, i18n } = useTranslation('payments');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const voidPayment = useVoidPayment(payment.clientId);
  const [voiding, setVoiding] = useState(false);
  const [reason, setReason] = useState('');
  const [reasonError, setReasonError] = useState<string>();
  const [error, setError] = useState<unknown>();
  const headingId = `payment-${payment.id}`;

  const submitVoid = async () => {
    setError(undefined);
    setReasonError(undefined);
    if (reason.trim() === '') {
      setReasonError('Payments.VoidReasonRequired');
      return;
    }
    try {
      await voidPayment.mutateAsync({ id: payment.id, reason });
      setVoiding(false);
      onChanged();
    } catch (caught) {
      const code = caught instanceof ApiError ? caught.errors.reason?.[0] : undefined;
      if (code) {
        setReasonError(code);
      } else {
        setError(caught);
      }
    }
  };

  return (
    <article
      className={[styles.card, payment.isVoided ? styles.voided : undefined]
        .filter(Boolean)
        .join(' ')}
      aria-labelledby={headingId}
    >
      <h3 id={headingId} className={styles.cardName}>
        {t('list.paymentTitle', {
          amount: formatMoney(payment.amount, i18n.language),
          method: t(`method.${payment.method}`),
        })}
      </h3>
      <p className={styles.cardMeta}>
        {[
          formatDate(payment.paidAt, i18n.language),
          payment.clientPackageName ?? t('list.noClientPackage'),
        ].join(' · ')}
      </p>
      {payment.note && <p className={styles.cardMeta}>{payment.note}</p>}
      {(payment.isVoided || payment.refundedAmount.amount > 0) && (
        <span className={styles.badges}>
          {payment.isVoided && <Badge tone="muted">{t('list.voided')}</Badge>}
          {payment.refundedAmount.amount > 0 && (
            <Badge tone="warning">
              {t('list.refunded', { amount: formatMoney(payment.refundedAmount, i18n.language) })}
            </Badge>
          )}
        </span>
      )}
      {payment.isVoided && payment.voidReason && (
        <p className={styles.cardMeta}>{t('list.voidReason', { reason: payment.voidReason })}</p>
      )}

      {error !== undefined && <Alert tone="error">{errorMessage(error)}</Alert>}

      {voiding ? (
        <Form
          aria-label={t('void.title')}
          onSubmit={(event) => {
            event.preventDefault();
            void submitVoid();
          }}
        >
          <TextField
            label={t('void.reason')}
            hint={t('void.reasonHelp')}
            maxLength={limits.voidReason.max}
            value={reason}
            error={reasonError ? translateCode(reasonError) : undefined}
            onChange={(event) => {
              setReason(event.target.value);
            }}
          />
          <Button type="submit" disabled={voidPayment.isPending}>
            {t('void.submit')}
          </Button>
          <Button
            variant="secondary"
            onClick={() => {
              setVoiding(false);
            }}
          >
            {t('void.keep')}
          </Button>
        </Form>
      ) : (
        !payment.isVoided &&
        payment.method !== 'Stripe' && (
          <div className={styles.actions}>
            <Button
              variant="secondary"
              onClick={() => {
                setVoiding(true);
              }}
            >
              {t('void.open')}
            </Button>
          </div>
        )
      )}
    </article>
  );
}
