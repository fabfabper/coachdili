import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { FormSection } from '@/shared/ui/FormSection';
import { TextAreaField } from '@/shared/ui/TextAreaField';
import { useAppointmentAction, type Appointment } from './api';
import { cancelSchema, type CancelFormValues } from './appointmentSchema';
import styles from './Appointments.module.css';

interface CancelFormProps {
  appointment: Appointment;
  onDone: (kind: 'cancel' | 'lateCancel') => void;
  onBack: () => void;
}

/** Cancel (credit back) or, when a package credit is used, late cancel (credit stays used). */
export function CancelForm({ appointment, onDone, onBack }: CancelFormProps) {
  const { t } = useTranslation('appointments');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const action = useAppointmentAction();
  const [error, setError] = useState<unknown>();
  const { register, handleSubmit, formState } = useForm<CancelFormValues>({
    resolver: zodResolver(cancelSchema),
    defaultValues: { reason: '' },
  });

  const submit = (kind: 'cancel' | 'lateCancel') =>
    handleSubmit(async ({ reason }) => {
      setError(undefined);
      try {
        await action.mutateAsync({
          appointment,
          action: { kind, reason: reason === '' ? null : reason },
        });
        onDone(kind);
      } catch (caught) {
        setError(caught);
      }
    });

  const reasonError = formState.errors.reason?.message;

  return (
    <Form onSubmit={(event) => void submit('cancel')(event)}>
      <FormSection legend={t('cancel.title')}>
        <TextAreaField
          label={t('fields.reason')}
          hint={t('cancel.reasonHint')}
          maxLength={500}
          error={reasonError ? translateCode(reasonError) : undefined}
          {...register('reason')}
        />
        {error !== undefined && <Alert tone="error">{errorMessage(error)}</Alert>}
        <div className={styles.actions}>
          <Button type="submit" disabled={formState.isSubmitting}>
            {appointment.clientPackageId === null ? t('cancel.confirm') : t('cancel.creditBack')}
          </Button>
          {appointment.clientPackageId !== null && (
            <Button
              variant="secondary"
              disabled={formState.isSubmitting}
              onClick={() => void submit('lateCancel')()}
            >
              {t('cancel.late')}
            </Button>
          )}
          <Button variant="secondary" onClick={onBack}>
            {t('back')}
          </Button>
        </div>
      </FormSection>
    </Form>
  );
}
