import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useParams } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { useProduct, useSetProductActive, useUpdateProduct, type Product } from './api';
import { ProductBadges } from './ProductBadges';
import { ProductForm } from './ProductForm';
import { toFormInput, toUpdateRequest, type ProductFormValues } from './productSchema';
import styles from './Packages.module.css';

export default function ProductEditPage() {
  const { productId = '' } = useParams();
  const { t } = useTranslation('packages');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const product = useProduct(productId);

  if (product.isPending) {
    return (
      <Page title={t('edit.title')}>
        <p role="status">{tCommon('loading')}</p>
      </Page>
    );
  }

  if (product.isError || product.data === undefined) {
    return (
      <Page title={t('edit.title')}>
        <Alert tone="error">{errorMessage(product.error)}</Alert>
        <ButtonLink to={routePaths.trainerProducts} variant="secondary">
          {t('edit.backToList')}
        </ButtonLink>
      </Page>
    );
  }

  return <ProductEdit product={product.data} />;
}

function ProductEdit({ product }: { product: Product }) {
  const { t } = useTranslation('packages');
  const errorMessage = useErrorMessage();
  const navigate = useNavigate();
  const update = useUpdateProduct(product.id);
  const setActive = useSetProductActive(product.id);
  const [statusError, setStatusError] = useState<unknown>();

  const save = async (values: ProductFormValues) => {
    await update.mutateAsync(toUpdateRequest(values));
    await navigate(routePaths.trainerProducts);
  };

  const toggleActive = async () => {
    setStatusError(undefined);
    try {
      await setActive.mutateAsync(!product.isActive);
    } catch (error) {
      setStatusError(error);
    }
  };

  return (
    <Page title={t('edit.title')}>
      <ProductForm
        key={product.id}
        defaultValues={toFormInput(product)}
        kindLocked
        submitLabel={t('edit.submit')}
        cancelHref={routePaths.trainerProducts}
        onSubmit={save}
      />

      <section className={styles.section} aria-labelledby="product-status">
        <h2 id="product-status">{t('edit.statusTitle')}</h2>
        <ProductBadges product={product} />
        <p>{product.isActive ? t('edit.activeText') : t('edit.inactiveText')}</p>
        {statusError !== undefined && <Alert tone="error">{errorMessage(statusError)}</Alert>}
        <div className={styles.actions}>
          <Button
            variant="secondary"
            disabled={setActive.isPending}
            onClick={() => void toggleActive()}
          >
            {product.isActive ? t('edit.deactivate') : t('edit.activate')}
          </Button>
        </div>
      </section>
    </Page>
  );
}
