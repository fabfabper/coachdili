import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm, useWatch } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { z } from 'zod';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { formatMoney } from '@/shared/lib/format';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { SelectField } from '@/shared/ui/SelectField';
import { TextField } from '@/shared/ui/TextField';
import { useProducts, useSellPackage } from './api';
import { amountSchema } from './productSchema';

const sellSchema = z.object({
  packageId: z.string().min(1, { error: 'ClientPackages.PackageRequired' }),
  price: z.union([
    z.literal('').transform(() => null),
    amountSchema('ClientPackages.PriceInvalid', { allowZero: true }),
  ]),
  validFrom: z.union([z.literal('').transform(() => null), z.iso.date()]),
});

type SellInput = z.input<typeof sellSchema>;
type SellValues = z.output<typeof sellSchema>;

const sellFields = ['packageId', 'price', 'validFrom'] as const;

interface SellPackageFormProps {
  clientId: string;
  onSold: () => void;
  onCancel: () => void;
}

/** Trainer sale of an active product; payment is recorded separately. */
export function SellPackageForm({ clientId, onSold, onCancel }: SellPackageFormProps) {
  const { t, i18n } = useTranslation('packages');
  const { t: tCommon } = useTranslation();
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const products = useProducts('Active');
  const sell = useSellPackage(clientId);
  const [formError, setFormError] = useState<unknown>();
  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm<SellInput, unknown, SellValues>({
    resolver: zodResolver(sellSchema),
    defaultValues: { packageId: '', price: '', validFrom: '' },
  });
  const packageId = useWatch({ control, name: 'packageId' });
  const selected = products.data?.find((product) => product.id === packageId);

  const errorFor = (field: (typeof sellFields)[number]) => {
    const message = errors[field]?.message;
    return message ? translateCode(message) : undefined;
  };

  const submit = handleSubmit(async (values) => {
    setFormError(undefined);
    try {
      await sell.mutateAsync(values);
      onSold();
    } catch (error) {
      if (!applyServerErrors(error, setError, sellFields)) {
        setFormError(error);
      }
    }
  });

  if (products.isPending) {
    return <p role="status">{tCommon('loading')}</p>;
  }

  if (products.isError || products.data === undefined) {
    return <Alert tone="error">{errorMessage(products.error)}</Alert>;
  }

  if (products.data.length === 0) {
    return (
      <>
        <p>{t('sell.noProducts')}</p>
        <Button variant="secondary" onClick={onCancel}>
          {t('form.cancel')}
        </Button>
      </>
    );
  }

  return (
    <Form onSubmit={(event) => void submit(event)} aria-label={t('sell.title')}>
      <SelectField
        label={t('sell.product')}
        options={[
          { value: '', label: t('sell.choose') },
          ...products.data.map((product) => ({
            value: product.id,
            label: `${product.name} (${formatMoney(product.price, i18n.language)})`,
          })),
        ]}
        error={errorFor('packageId')}
        {...register('packageId')}
      />
      <TextField
        label={t('sell.price')}
        hint={
          selected
            ? t('sell.priceHelpWithDefault', { price: formatMoney(selected.price, i18n.language) })
            : t('sell.priceHelp')
        }
        inputMode="decimal"
        autoComplete="off"
        error={errorFor('price')}
        {...register('price')}
      />
      <TextField
        label={t('sell.validFrom')}
        hint={t('sell.validFromHelp')}
        type="date"
        error={errorFor('validFrom')}
        {...register('validFrom')}
      />
      {formError !== undefined && <Alert tone="error">{errorMessage(formError)}</Alert>}
      <Button type="submit" disabled={isSubmitting}>
        {isSubmitting ? t('form.saving') : t('sell.submit')}
      </Button>
      <Button variant="secondary" onClick={onCancel}>
        {t('form.cancel')}
      </Button>
    </Form>
  );
}
