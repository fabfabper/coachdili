import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useClientPackages } from '@/features/packages';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { formatMoney } from '@/shared/lib/format';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { SelectField } from '@/shared/ui/SelectField';
import { TextAreaField } from '@/shared/ui/TextAreaField';
import { TextField } from '@/shared/ui/TextField';
import { useRecordPayment } from './api';
import {
  limits,
  manualMethods,
  paymentFields,
  paymentSchema,
  type PaymentFormInput,
  type PaymentFormValues,
} from './paymentSchema';

interface RecordPaymentFormProps {
  clientId: string;
  currency: string | undefined;
  /** Today in the practice time zone (`yyyy-MM-dd`), the default payment date. */
  today: string;
  onRecorded: () => void;
  onCancel: () => void;
}

/** Records money received outside Stripe; optionally for one of the client's packages. */
export function RecordPaymentForm({
  clientId,
  currency,
  today,
  onRecorded,
  onCancel,
}: RecordPaymentFormProps) {
  const { t, i18n } = useTranslation('payments');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const clientPackages = useClientPackages(clientId);
  const record = useRecordPayment(clientId);
  const [formError, setFormError] = useState<unknown>();
  // Packages with an outstanding amount first: they are the usual reason for a payment.
  const payable = (clientPackages.data ?? [])
    .filter((item) => item.status !== 'Cancelled')
    .sort(
      (a, b) => Number(b.outstandingAmount.amount > 0) - Number(a.outstandingAmount.amount > 0),
    );
  const firstOutstanding = payable.find((item) => item.outstandingAmount.amount > 0);
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<PaymentFormInput, unknown, PaymentFormValues>({
    resolver: zodResolver(paymentSchema),
    values: {
      amount: firstOutstanding ? firstOutstanding.outstandingAmount.amount.toFixed(2) : '',
      method: 'Cash',
      paidAt: today,
      clientPackageId: firstOutstanding?.id ?? '',
      note: '',
    },
    resetOptions: { keepDirtyValues: true },
  });

  const errorFor = (field: (typeof paymentFields)[number]) => {
    const message = errors[field]?.message;
    return message ? translateCode(message) : undefined;
  };

  const submit = handleSubmit(async (values) => {
    setFormError(undefined);
    try {
      await record.mutateAsync(values);
      onRecorded();
    } catch (error) {
      if (!applyServerErrors(error, setError, paymentFields)) {
        setFormError(error);
      }
    }
  });

  return (
    <Form onSubmit={(event) => void submit(event)} aria-label={t('record.title')}>
      <TextField
        label={t('fields.amount', { currency: currency ?? '' })}
        inputMode="decimal"
        autoComplete="off"
        error={errorFor('amount')}
        {...register('amount')}
      />
      <SelectField
        label={t('fields.method')}
        options={manualMethods.map((method) => ({ value: method, label: t(`method.${method}`) }))}
        error={errorFor('method')}
        {...register('method')}
      />
      <TextField
        label={t('fields.paidAt')}
        type="date"
        max={today}
        error={errorFor('paidAt')}
        {...register('paidAt')}
      />
      <SelectField
        label={t('fields.clientPackage')}
        hint={t('record.clientPackageHelp')}
        options={[
          { value: '', label: t('record.noClientPackage') },
          ...payable.map((item) => ({
            value: item.id,
            label:
              item.outstandingAmount.amount > 0
                ? t('record.clientPackageOption', {
                    name: item.name,
                    outstanding: formatMoney(item.outstandingAmount, i18n.language),
                  })
                : item.name,
          })),
        ]}
        error={errorFor('clientPackageId')}
        {...register('clientPackageId')}
      />
      <TextAreaField
        label={t('fields.note')}
        hint={t('record.noteHelp', { max: limits.note.max })}
        maxLength={limits.note.max}
        rows={2}
        error={errorFor('note')}
        {...register('note')}
      />
      {formError !== undefined && <Alert tone="error">{errorMessage(formError)}</Alert>}
      <Button type="submit" disabled={isSubmitting}>
        {isSubmitting ? t('record.saving') : t('record.submit')}
      </Button>
      <Button variant="secondary" onClick={onCancel}>
        {t('record.cancel')}
      </Button>
    </Form>
  );
}
