import { useTranslation } from 'react-i18next';
import { formatDate, formatMoney } from '@/shared/lib/format';
import type { Offer } from './offer';
import styles from './Booking.module.css';

/** Name and key facts of an offer (inline content, usable inside links). */
export function OfferSummary({ offer }: { offer: Offer }) {
  const { t, i18n } = useTranslation('booking');
  if (offer.kind === 'credit') {
    const { clientPackage } = offer;
    return (
      <>
        <span className={styles.name}>{clientPackage.name}</span>
        <span className={styles.meta}>
          {[
            t('creditsLeft', { count: clientPackage.remainingCredits }),
            t('minutes', { count: offer.durationMinutes }),
            clientPackage.validUntil
              ? t('validUntil', { date: formatDate(clientPackage.validUntil, i18n.language) })
              : undefined,
          ]
            .filter(Boolean)
            .join(' · ')}
        </span>
      </>
    );
  }
  return (
    <>
      <span className={styles.name}>{offer.product.name}</span>
      <span className={styles.meta}>
        {t('minutes', { count: offer.durationMinutes })} ·{' '}
        {formatMoney(offer.product.price, i18n.language)}
      </span>
    </>
  );
}
