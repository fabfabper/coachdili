import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ProductSummary } from '@/features/packages';
import { usePublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatMoney } from '@/shared/lib/format';
import { redirectTo } from '@/shared/lib/redirect';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { useCreateOrder, useShop, type ShopItem } from './api';
import styles from './Shop.module.css';

/** Client: products that can be bought online; buying redirects to Stripe Checkout. */
export default function ShopPage() {
  const { t } = useTranslation('shop');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const publicSettings = usePublicSettings();
  const enabled = publicSettings.data?.onlinePaymentsEnabled === true;
  const shop = useShop(enabled);

  if (publicSettings.isPending) {
    return (
      <Page title={t('shop.title')}>
        <p role="status">{tCommon('loading')}</p>
      </Page>
    );
  }

  if (!enabled) {
    return (
      <Page title={t('shop.title')}>
        <p>{t('shop.disabled')}</p>
      </Page>
    );
  }

  return (
    <Page title={t('shop.title')}>
      <p>{t('shop.intro')}</p>
      {shop.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : shop.isError || shop.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(shop.error)}</Alert>
          <Button variant="secondary" onClick={() => void shop.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : shop.data.length === 0 ? (
        <p>{t('shop.empty')}</p>
      ) : (
        <ShopList items={shop.data} />
      )}
      <div className={styles.section}>
        <ButtonLink to={routePaths.clientPackages} variant="secondary">
          {t('shop.myPackages')}
        </ButtonLink>
      </div>
    </Page>
  );
}

function ShopList({ items }: { items: ShopItem[] }) {
  const { t, i18n } = useTranslation('shop');
  const errorMessage = useErrorMessage();
  const createOrder = useCreateOrder();
  const [buying, setBuying] = useState<string>();
  const [error, setError] = useState<unknown>();

  const buy = async (item: ShopItem) => {
    setError(undefined);
    setBuying(item.id);
    try {
      const order = await createOrder.mutateAsync(item.id);
      // Stripe Checkout is a redirect (docs/payments.md §3); the button stays disabled while leaving.
      redirectTo(order.checkoutUrl);
    } catch (caught) {
      setError(caught);
      setBuying(undefined);
    }
  };

  return (
    <>
      {buying && error === undefined && <p role="status">{t('shop.redirecting')}</p>}
      {error !== undefined && <Alert tone="error">{errorMessage(error)}</Alert>}
      <ul className={styles.list}>
        {items.map((item) => {
          const headingId = `shop-item-${item.id}`;
          return (
            <li key={item.id}>
              <article className={styles.card} aria-labelledby={headingId}>
                <h2 id={headingId} className={styles.cardName}>
                  {item.name}
                </h2>
                <span className={styles.badges}>
                  <Badge>{t(`kind.${item.kind}`)}</Badge>
                </span>
                {item.description && <p className={styles.description}>{item.description}</p>}
                <p className={styles.cardMeta}>
                  <ProductSummary
                    sessionCount={item.sessionCount}
                    sessionDurationMinutes={item.sessionDurationMinutes}
                    validityDays={item.validityDays}
                  />
                </p>
                <p className={styles.price}>{formatMoney(item.price, i18n.language)}</p>
                <Button
                  disabled={buying !== undefined}
                  aria-describedby={headingId}
                  onClick={() => void buy(item)}
                >
                  {buying === item.id ? t('shop.redirectingShort') : t('shop.buy')}
                </Button>
              </article>
            </li>
          );
        })}
      </ul>
      <p className={styles.cardMeta}>{t('shop.stripeNote')}</p>
    </>
  );
}
