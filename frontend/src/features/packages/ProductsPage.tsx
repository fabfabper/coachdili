import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { routePaths, trainerProductEditPath } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { SelectField } from '@/shared/ui/SelectField';
import { useProducts, type ProductStatusFilter } from './api';
import { ProductBadges } from './ProductBadges';
import { ProductSummary } from './ProductSummary';
import styles from './Packages.module.css';

const statusFilters = [
  'All',
  'Active',
  'Inactive',
] as const satisfies readonly ProductStatusFilter[];

function parseStatus(value: string | null): ProductStatusFilter {
  return statusFilters.find((status) => status === value) ?? 'All';
}

/** Trainer: all products (packages and single sessions) in shop order. The filter lives in the URL. */
export default function ProductsPage() {
  const { t } = useTranslation('packages');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const [searchParams, setSearchParams] = useSearchParams();
  const status = parseStatus(searchParams.get('status'));
  const products = useProducts(status);

  return (
    <Page title={t('list.title')}>
      <div className={styles.toolbar}>
        <p>{t('list.intro')}</p>
        <ButtonLink to={routePaths.trainerProductNew}>{t('list.new')}</ButtonLink>
        <SelectField
          label={t('list.statusFilter')}
          value={status}
          options={statusFilters.map((value) => ({
            value,
            label: t(`list.statusFilters.${value}`),
          }))}
          onChange={(event) => {
            const next = parseStatus(event.target.value);
            setSearchParams(next === 'All' ? {} : { status: next });
          }}
        />
      </div>

      {products.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : products.isError || products.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(products.error)}</Alert>
          <Button variant="secondary" onClick={() => void products.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : products.data.length === 0 ? (
        <p>{status === 'All' ? t('list.empty') : t('list.noResults')}</p>
      ) : (
        <ul className={styles.list}>
          {products.data.map((product) => (
            <li key={product.id}>
              <Link to={trainerProductEditPath(product.id)} className={styles.card}>
                <span className={styles.cardName}>{product.name}</span>
                <span className={styles.cardMeta}>
                  <ProductSummary {...product} />
                </span>
                <ProductBadges product={product} />
              </Link>
            </li>
          ))}
        </ul>
      )}
    </Page>
  );
}
