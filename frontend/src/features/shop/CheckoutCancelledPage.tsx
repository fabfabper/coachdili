import { useEffect, useRef } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { ApiError } from '@/shared/api/ApiError';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { useCancelOrder, useMyOrder } from './api';
import styles from './Shop.module.css';

/** Stripe cancel URL: cancels the pending order (expires the checkout) and offers to try again. */
export default function CheckoutCancelledPage() {
  const { t } = useTranslation('shop');
  const errorMessage = useErrorMessage();
  const [searchParams] = useSearchParams();
  const orderId = searchParams.get('orderId') ?? '';
  const cancel = useCancelOrder();
  // Only to know whether this was a book & pay (no polling: the order is not pending any more).
  const order = useMyOrder(cancel.isIdle || cancel.isPending ? '' : orderId, 0);
  const bookAndPay = order.data?.purpose === 'BookAndPay';
  const started = useRef(false);

  useEffect(() => {
    // Once per page view (StrictMode runs effects twice in development; the API call is idempotent anyway).
    if (orderId !== '' && !started.current) {
      started.current = true;
      cancel.mutate(orderId);
    }
  }, [cancel, orderId]);

  const notPending = cancel.error instanceof ApiError && cancel.error.code === 'Orders.NotPending';

  return (
    <Page title={t('checkout.cancelledTitle')}>
      {orderId === '' ? (
        <p>{t('checkout.cancelled')}</p>
      ) : cancel.isPending || cancel.isIdle ? (
        <p role="status">{t('checkout.cancelling')}</p>
      ) : notPending ? (
        <Alert tone="info">{t('checkout.alreadyClosed')}</Alert>
      ) : cancel.isError ? (
        <Alert tone="error">{errorMessage(cancel.error)}</Alert>
      ) : (
        <p>{t('checkout.cancelled')}</p>
      )}
      {bookAndPay ? (
        <div className={styles.actions}>
          <ButtonLink to={routePaths.clientBook}>{t('checkout.bookAgain')}</ButtonLink>
          <ButtonLink to={routePaths.clientAppointments} variant="secondary">
            {t('checkout.toMyAppointments')}
          </ButtonLink>
        </div>
      ) : (
        <div className={styles.actions}>
          <ButtonLink to={routePaths.clientShop}>{t('checkout.tryAgain')}</ButtonLink>
          <ButtonLink to={routePaths.clientPackages} variant="secondary">
            {t('checkout.toMyPackages')}
          </ButtonLink>
        </div>
      )}
    </Page>
  );
}
