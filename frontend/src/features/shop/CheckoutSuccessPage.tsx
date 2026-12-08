import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { ORDER_POLL_TIMEOUT_MS, useMyOrder, useRefreshMyPurchases } from './api';
import styles from './Shop.module.css';

/**
 * Stripe success URL. The redirect is no proof of payment: the page polls the order until the webhook has
 * marked it paid (docs/frontend.md §6).
 */
export default function CheckoutSuccessPage() {
  const { t } = useTranslation('shop');
  const errorMessage = useErrorMessage();
  const [searchParams] = useSearchParams();
  const orderId = searchParams.get('orderId') ?? '';
  const [pollingSince] = useState(() => Date.now());
  const [timedOut, setTimedOut] = useState(false);
  const order = useMyOrder(orderId, pollingSince);
  const refreshMyPurchases = useRefreshMyPurchases();
  const status = order.data?.status;

  useEffect(() => {
    const timer = setTimeout(() => {
      setTimedOut(true);
    }, ORDER_POLL_TIMEOUT_MS);
    return () => {
      clearTimeout(timer);
    };
  }, []);

  useEffect(() => {
    if (status === 'Paid') {
      void refreshMyPurchases();
    }
    // Refresh once when the order becomes paid.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [status]);

  const links = (
    <div className={styles.actions}>
      <ButtonLink to={routePaths.clientPackages}>{t('checkout.toMyPackages')}</ButtonLink>
      <ButtonLink to={routePaths.clientShop} variant="secondary">
        {t('checkout.toShop')}
      </ButtonLink>
    </div>
  );

  if (orderId === '') {
    return (
      <Page title={t('checkout.successTitle')}>
        <Alert tone="error">{t('checkout.missingOrder')}</Alert>
        {links}
      </Page>
    );
  }

  if (order.isError) {
    return (
      <Page title={t('checkout.successTitle')}>
        <Alert tone="error">{errorMessage(order.error)}</Alert>
        {links}
      </Page>
    );
  }

  if (order.data === undefined || status === 'Pending') {
    return (
      <Page title={t('checkout.successTitle')}>
        <p role="status">
          {timedOut && order.data !== undefined
            ? t('checkout.stillProcessing')
            : t('checkout.confirming')}
        </p>
        {timedOut && links}
      </Page>
    );
  }

  return (
    <Page title={status === 'Paid' ? t('checkout.paidTitle') : t('checkout.successTitle')}>
      {status === 'Paid' ? (
        <Alert tone="info">{t('checkout.paid', { product: order.data.productName })}</Alert>
      ) : (
        <Alert tone="error">{t(`checkout.notPaid.${status ?? 'Failed'}`)}</Alert>
      )}
      {links}
    </Page>
  );
}
