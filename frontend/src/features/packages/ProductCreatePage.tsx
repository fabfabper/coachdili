import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { routePaths } from '@/shared/routing/routePaths';
import { Page } from '@/shared/ui/Page';
import { useCreateProduct } from './api';
import { ProductForm } from './ProductForm';
import { emptyProduct, toUpdateRequest, type ProductFormValues } from './productSchema';

export default function ProductCreatePage() {
  const { t } = useTranslation('packages');
  const navigate = useNavigate();
  const create = useCreateProduct();

  const save = async (values: ProductFormValues) => {
    await create.mutateAsync({ kind: values.kind, ...toUpdateRequest(values) });
    await navigate(routePaths.trainerProducts);
  };

  return (
    <Page title={t('create.title')}>
      <ProductForm
        defaultValues={emptyProduct()}
        submitLabel={t('create.submit')}
        cancelHref={routePaths.trainerProducts}
        onSubmit={save}
      />
    </Page>
  );
}
