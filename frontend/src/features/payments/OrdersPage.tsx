import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { usePublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDateTime, formatMoney } from '@/shared/lib/format';
import { trainerClientPath } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { Page } from '@/shared/ui/Page';
import { SelectField } from '@/shared/ui/SelectField';
import { ORDERS_PAGE_SIZE, useOrders, type OrderStatus } from './api';
import styles from './Payments.module.css';

const statuses = [
  'Pending',
  'Paid',
  'Expired',
  'Cancelled',
  'Failed',
] as const satisfies readonly OrderStatus[];

const statusTone: Record<OrderStatus, 'success' | 'warning' | 'muted' | 'neutral'> = {
  Pending: 'warning',
  Paid: 'success',
  Expired: 'muted',
  Cancelled: 'muted',
  Failed: 'neutral',
};

function parseStatus(value: string | null): OrderStatus | undefined {
  return statuses.find((status) => status === value);
}

function parsePage(value: string | null): number {
  const page = Number(value);
  return Number.isInteger(page) && page > 0 ? page : 1;
}

/** Trainer: online orders (Stripe), newest first. Filter and page live in the URL. */
export default function OrdersPage() {
  const { t, i18n } = useTranslation('payments');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const { data: publicSettings } = usePublicSettings();
  const [searchParams, setSearchParams] = useSearchParams();
  const status = parseStatus(searchParams.get('status'));
  const page = parsePage(searchParams.get('page'));
  const orders = useOrders({ status, page });

  const update = (changes: { status?: OrderStatus | undefined; page?: number }) => {
    const next = { status, page: 1, ...changes };
    const params = new URLSearchParams();
    if (next.status) params.set('status', next.status);
    if (next.page > 1) params.set('page', String(next.page));
    setSearchParams(params);
  };

  const totalPages = orders.data
    ? Math.max(1, Math.ceil(orders.data.totalCount / ORDERS_PAGE_SIZE))
    : 1;
  const dateTime = (iso: string) =>
    publicSettings ? formatDateTime(iso, i18n.language, publicSettings.timeZone) : '';

  return (
    <Page title={t('orders.title')}>
      <div className={styles.toolbar}>
        <p>{t('orders.intro')}</p>
        <SelectField
          label={t('orders.statusFilter')}
          value={status ?? ''}
          options={[
            { value: '', label: t('orders.allStatuses') },
            ...statuses.map((value) => ({ value, label: t(`orders.status.${value}`) })),
          ]}
          onChange={(event) => {
            update({ status: parseStatus(event.target.value) });
          }}
        />
      </div>

      {orders.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : orders.isError || orders.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(orders.error)}</Alert>
          <Button variant="secondary" onClick={() => void orders.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : orders.data.items.length === 0 ? (
        <p>{status ? t('orders.noResults') : t('orders.empty')}</p>
      ) : (
        <>
          <p role="status">{t('orders.count', { count: orders.data.totalCount })}</p>
          <ul
            className={styles.list}
            aria-label={t('orders.title')}
            aria-busy={orders.isPlaceholderData}
          >
            {orders.data.items.map((order) => (
              <li key={order.id} className={styles.card}>
                <p className={styles.cardName}>
                  {order.productName} · {formatMoney(order.amount, i18n.language)}
                </p>
                <Link to={trainerClientPath(order.clientId)}>
                  {order.clientLastName}, {order.clientFirstName}
                </Link>
                <p className={styles.cardMeta}>
                  {order.paidAt
                    ? t('orders.paidAt', { date: dateTime(order.paidAt) })
                    : t('orders.createdAt', { date: dateTime(order.createdAt) })}
                </p>
                <span className={styles.badges}>
                  <Badge tone={statusTone[order.status]}>
                    {t(`orders.status.${order.status}`)}
                  </Badge>
                </span>
              </li>
            ))}
          </ul>
          {totalPages > 1 && (
            <nav className={styles.pagination} aria-label={t('list.pagination')}>
              <Button
                variant="secondary"
                disabled={page <= 1}
                onClick={() => {
                  update({ page: page - 1 });
                }}
              >
                {t('list.previous')}
              </Button>
              <span>{t('list.pageOf', { page, total: totalPages })}</span>
              <Button
                variant="secondary"
                disabled={page >= totalPages}
                onClick={() => {
                  update({ page: page + 1 });
                }}
              >
                {t('list.next')}
              </Button>
            </nav>
          )}
        </>
      )}
    </Page>
  );
}
