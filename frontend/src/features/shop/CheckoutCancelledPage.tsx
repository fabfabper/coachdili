import { useEffect, useRef } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { ApiError } from '@/shared/api/ApiError';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { useCancelOrder } from './api';
import styles from './Shop.module.css';

/** Stripe cancel URL: cancels the pending order (expires the checkout) and offers to try again. */
export default function CheckoutCancelledPage() {
  const { t } = useTranslation('shop');
  const errorMessage = useErrorMessage();
  const [searchParams] = useSearchParams();
  const orderId = searchParams.get('orderId') ?? '';
  const cancel = useCancelOrder();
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
      <div className={styles.actions}>
        <ButtonLink to={routePaths.clientShop}>{t('checkout.tryAgain')}</ButtonLink>
        <ButtonLink to={routePaths.clientPackages} variant="secondary">
          {t('checkout.toMyPackages')}
        </ButtonLink>
      </div>
    </Page>
  );
}
