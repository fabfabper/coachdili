import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { usePublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDate, formatMoney } from '@/shared/lib/format';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { MY_PAYMENTS_PAGE_SIZE, useMyPackages, useMyPayments, type MyPackage } from './api';
import styles from './Shop.module.css';

const statusTone = {
  Active: 'success',
  Exhausted: 'muted',
  Expired: 'warning',
  Cancelled: 'muted',
} as const;

/** Client: own packages (credits, validity, open amounts) and payments. */
export default function MyPackagesPage() {
  const { t } = useTranslation('shop');
  const { data: publicSettings } = usePublicSettings();

  return (
    <Page title={t('mine.title')}>
      <MyPackagesSection />
      {publicSettings?.onlinePaymentsEnabled && (
        <div className={styles.section}>
          <ButtonLink to={routePaths.clientShop}>{t('mine.toShop')}</ButtonLink>
        </div>
      )}
      <MyPaymentsSection />
    </Page>
  );
}

function MyPackagesSection() {
  const { t } = useTranslation('shop');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const packages = useMyPackages();

  return (
    <section className={styles.section} aria-labelledby="my-packages">
      <h2 id="my-packages">{t('mine.packages')}</h2>
      {packages.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : packages.isError || packages.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(packages.error)}</Alert>
          <Button variant="secondary" onClick={() => void packages.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : packages.data.length === 0 ? (
        <p>{t('mine.noPackages')}</p>
      ) : (
        <ul className={styles.list}>
          {packages.data.map((item) => (
            <li key={item.id}>
              <MyPackageCard item={item} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

function MyPackageCard({ item }: { item: MyPackage }) {
  const { t, i18n } = useTranslation('shop');
  const headingId = `my-package-${item.id}`;
  const outstanding = item.outstandingAmount.amount;

  return (
    <article className={styles.card} aria-labelledby={headingId}>
      <h3 id={headingId} className={styles.cardName}>
        {item.name}
      </h3>
      <span className={styles.badges}>
        <Badge tone={statusTone[item.status]}>{t(`mine.status.${item.status}`)}</Badge>
      </span>
      <p className={styles.price}>
        {t('mine.credits', { remaining: item.remainingCredits, total: item.sessionCount })}
      </p>
      <p className={styles.cardMeta}>
        {item.validUntil
          ? t('mine.validUntil', {
              until: formatDate(item.validUntil, i18n.language),
              minutes: item.sessionDurationMinutes,
            })
          : t('mine.noExpiry', { minutes: item.sessionDurationMinutes })}
      </p>
      {outstanding > 0 && (
        <p>
          {t('mine.outstanding', { amount: formatMoney(item.outstandingAmount, i18n.language) })}
        </p>
      )}
    </article>
  );
}

function MyPaymentsSection() {
  const { t, i18n } = useTranslation('shop');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const [page, setPage] = useState(1);
  const payments = useMyPayments(page);
  const totalPages = payments.data
    ? Math.max(1, Math.ceil(payments.data.totalCount / MY_PAYMENTS_PAGE_SIZE))
    : 1;

  return (
    <section className={styles.section} aria-labelledby="my-payments">
      <h2 id="my-payments">{t('mine.payments')}</h2>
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
        <p>{t('mine.noPayments')}</p>
      ) : (
        <>
          <ul
            className={styles.list}
            aria-label={t('mine.payments')}
            aria-busy={payments.isPlaceholderData}
          >
            {payments.data.items.map((payment) => (
              <li key={payment.id} className={styles.card}>
                <p className={styles.cardName}>{formatMoney(payment.amount, i18n.language)}</p>
                <p className={styles.cardMeta}>
                  {[
                    formatDate(payment.paidAt, i18n.language),
                    t(`mine.method.${payment.method}`),
                    payment.clientPackageName,
                  ]
                    .filter(Boolean)
                    .join(' · ')}
                </p>
                {payment.refundedAmount.amount > 0 && (
                  <p>
                    {t('mine.refunded', {
                      amount: formatMoney(payment.refundedAmount, i18n.language),
                    })}
                  </p>
                )}
              </li>
            ))}
          </ul>
          {totalPages > 1 && (
            <nav className={styles.pagination} aria-label={t('mine.pagination')}>
              <Button
                variant="secondary"
                disabled={page <= 1}
                onClick={() => {
                  setPage(page - 1);
                }}
              >
                {t('mine.previous')}
              </Button>
              <span>{t('mine.pageOf', { page, total: totalPages })}</span>
              <Button
                variant="secondary"
                disabled={page >= totalPages}
                onClick={() => {
                  setPage(page + 1);
                }}
              >
                {t('mine.next')}
              </Button>
            </nav>
          )}
        </>
      )}
    </section>
  );
}
