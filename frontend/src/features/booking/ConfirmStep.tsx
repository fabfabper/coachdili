import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { PublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDateTime, formatMoney, formatTime } from '@/shared/lib/format';
import { redirectTo } from '@/shared/lib/redirect';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { useBookAndPay, useBookWithCredit } from './api';
import type { Offer } from './offer';
import styles from './Booking.module.css';

interface ConfirmStepProps {
  offer: Offer;
  start: string;
  settings: PublicSettings;
  onBooked: () => void;
  onChooseOtherTime: () => void;
}

/** Step 3: summary with cancellation rule; book with the credit, or reserve the slot and pay online. */
export function ConfirmStep({
  offer,
  start,
  settings,
  onBooked,
  onChooseOtherTime,
}: ConfirmStepProps) {
  const { t, i18n } = useTranslation('booking');
  const errorMessage = useErrorMessage();
  const bookWithCredit = useBookWithCredit();
  const bookAndPay = useBookAndPay();
  const [redirecting, setRedirecting] = useState(false);
  const [error, setError] = useState<unknown>();
  const { timeZone } = settings;
  const end = new Date(Date.parse(start) + offer.durationMinutes * 60_000).toISOString();
  const freeUntil = new Date(
    Date.parse(start) - settings.cancellationDeadlineHours * 3_600_000,
  ).toISOString();
  const busy = bookWithCredit.isPending || bookAndPay.isPending || redirecting;

  const confirm = async () => {
    setError(undefined);
    try {
      if ('clientPackageId' in offer.choice) {
        await bookWithCredit.mutateAsync({ start, clientPackageId: offer.choice.clientPackageId });
        onBooked();
      } else {
        const checkout = await bookAndPay.mutateAsync({ start, packageId: offer.choice.packageId });
        // Stripe Checkout is a redirect; the success page confirms the payment (docs/frontend.md §6).
        setRedirecting(true);
        redirectTo(checkout.checkoutUrl);
      }
    } catch (caught) {
      setError(caught);
    }
  };

  return (
    <section className={styles.section} aria-labelledby="confirm-booking">
      <h2 id="confirm-booking">{t('confirm.title')}</h2>
      <dl className={styles.details}>
        <dt>{t('confirm.when')}</dt>
        <dd>
          {t('confirm.timeRange', {
            start: formatDateTime(start, i18n.language, timeZone),
            end: formatTime(end, i18n.language, timeZone),
          })}
        </dd>
        <dt>{offer.kind === 'credit' ? t('confirm.package') : t('confirm.product')}</dt>
        <dd>{offer.kind === 'credit' ? offer.clientPackage.name : offer.product.name}</dd>
        {offer.kind === 'pay' && (
          <>
            <dt>{t('confirm.price')}</dt>
            <dd>{formatMoney(offer.product.price, i18n.language)}</dd>
          </>
        )}
      </dl>
      <p>
        {t('confirm.cancellation', {
          count: settings.cancellationDeadlineHours,
          date: formatDateTime(freeUntil, i18n.language, timeZone),
        })}
      </p>
      {offer.kind === 'pay' && (
        <p>{t('confirm.payHint', { count: settings.checkoutTimeoutMinutes })}</p>
      )}
      {error !== undefined && <Alert tone="error">{errorMessage(error)}</Alert>}
      {redirecting && <p role="status">{t('confirm.redirecting')}</p>}
      <div className={styles.actions}>
        <Button disabled={busy} onClick={() => void confirm()}>
          {offer.kind === 'credit' ? t('confirm.book') : t('confirm.pay')}
        </Button>
        <Button variant="secondary" disabled={busy} onClick={onChooseOtherTime}>
          {t('confirm.otherTime')}
        </Button>
      </div>
    </section>
  );
}
