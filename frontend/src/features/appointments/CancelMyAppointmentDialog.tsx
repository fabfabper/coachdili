import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDateTime } from '@/shared/lib/format';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Dialog } from '@/shared/ui/Dialog';
import { Form } from '@/shared/ui/Form';
import { TextAreaField } from '@/shared/ui/TextAreaField';
import { useCancelMyAppointment, type MyAppointment } from './api';
import { cancelSchema, type CancelFormValues } from './appointmentSchema';
import styles from './Appointments.module.css';

interface CancelMyAppointmentDialogProps {
  appointment: MyAppointment;
  timeZone: string;
  onClose: () => void;
  onCancelled: (late: boolean) => void;
}

/** Client cancels: free before the deadline (credit back), afterwards the credit stays used. */
export function CancelMyAppointmentDialog({
  appointment,
  timeZone,
  onClose,
  onCancelled,
}: CancelMyAppointmentDialogProps) {
  const { t, i18n } = useTranslation('appointments');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const cancel = useCancelMyAppointment();
  const { register, handleSubmit, formState } = useForm<CancelFormValues>({
    resolver: zodResolver(cancelSchema),
    defaultValues: { reason: '' },
  });
  const format = (iso: string) => formatDateTime(iso, i18n.language, timeZone);
  const [now] = useState(() => Date.now());
  const late = Date.parse(appointment.freeCancellationUntil) <= now;

  const onSubmit = handleSubmit(async ({ reason }) => {
    try {
      await cancel.mutateAsync({ id: appointment.id, reason: reason === '' ? null : reason });
      onCancelled(late);
    } catch {
      // Shown below from the mutation state.
    }
  });

  const reasonError = formState.errors.reason?.message;

  return (
    <Dialog title={t('mine.cancel.title')} onClose={onClose}>
      <p className={styles.time}>{format(appointment.start)}</p>
      {late ? (
        <Alert tone="error">
          {t('mine.cancel.late', { date: format(appointment.freeCancellationUntil) })}
        </Alert>
      ) : (
        <p>{t('mine.cancel.free')}</p>
      )}
      <Form onSubmit={(event) => void onSubmit(event)}>
        <TextAreaField
          label={t('mine.cancel.reason')}
          hint={t('mine.cancel.reasonHint')}
          maxLength={500}
          error={reasonError ? translateCode(reasonError) : undefined}
          {...register('reason')}
        />
        {cancel.isError && <Alert tone="error">{errorMessage(cancel.error)}</Alert>}
        <div className={styles.actions}>
          <Button type="submit" disabled={formState.isSubmitting}>
            {late ? t('mine.cancel.confirmLate') : t('mine.cancel.confirm')}
          </Button>
          <Button variant="secondary" onClick={onClose}>
            {t('mine.cancel.keep')}
          </Button>
        </div>
      </Form>
    </Dialog>
  );
}
