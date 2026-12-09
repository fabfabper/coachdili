import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm, useWatch } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { toZonedDateTime, zonedDateTimeToDate } from '@/shared/lib/timeZone';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { FormSection } from '@/shared/ui/FormSection';
import { TextField } from '@/shared/ui/TextField';
import { useRescheduleAppointment, useTrainerSlots, type Appointment } from './api';
import { durationMinutes, isOverridable } from './appointmentRules';
import { rescheduleSchema, type RescheduleFormValues } from './appointmentSchema';
import { SlotPicker } from './SlotPicker';
import styles from './Appointments.module.css';

interface RescheduleFormProps {
  appointment: Appointment;
  timeZone: string;
  onDone: () => void;
  onBack: () => void;
}

/** New start for a scheduled appointment (same duration), with the free slots of the chosen day. */
export function RescheduleForm({ appointment, timeZone, onDone, onBack }: RescheduleFormProps) {
  const { t } = useTranslation('appointments');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const reschedule = useRescheduleAppointment();
  const [failure, setFailure] = useState<{ error: unknown; overridable: boolean }>();
  const { register, handleSubmit, control, setValue, formState } = useForm<RescheduleFormValues>({
    resolver: zodResolver(rescheduleSchema),
    defaultValues: toZonedDateTime(appointment.start, timeZone),
  });
  const [date, time] = useWatch({ control, name: ['date', 'time'] });
  const slots = useTrainerSlots(date || undefined, durationMinutes(appointment));

  const submit = (allowRuleOverride: boolean) =>
    handleSubmit(async (values) => {
      setFailure(undefined);
      try {
        await reschedule.mutateAsync({
          appointment,
          start: zonedDateTimeToDate(values.date, values.time, timeZone).toISOString(),
          allowRuleOverride,
        });
        onDone();
      } catch (error) {
        setFailure({ error, overridable: !allowRuleOverride && isOverridable(error) });
      }
    });

  const fieldError = (message: string | undefined) =>
    message ? translateCode(message) : undefined;

  return (
    <Form onSubmit={(event) => void submit(false)(event)}>
      <FormSection legend={t('reschedule.title')}>
        <p className={styles.meta}>{t('timeZoneHint', { timeZone })}</p>
        <div className={styles.fieldRow}>
          <TextField
            label={t('fields.date')}
            type="date"
            error={fieldError(formState.errors.date?.message)}
            {...register('date')}
          />
          <TextField
            label={t('fields.time')}
            type="time"
            error={fieldError(formState.errors.time?.message)}
            {...register('time')}
          />
        </div>
        <SlotPicker
          slots={slots}
          timeZone={timeZone}
          selectedTime={time}
          onSelect={(selected) => {
            setValue('time', selected, { shouldValidate: true });
          }}
        />
        {failure && <Alert tone="error">{errorMessage(failure.error)}</Alert>}
        {failure?.overridable && (
          <>
            <p>{t('override.question')}</p>
            <Button
              variant="secondary"
              disabled={formState.isSubmitting}
              onClick={() => void submit(true)()}
            >
              {t('override.reschedule')}
            </Button>
          </>
        )}
        <div className={styles.actions}>
          <Button type="submit" disabled={formState.isSubmitting}>
            {t('reschedule.save')}
          </Button>
          <Button variant="secondary" onClick={onBack}>
            {t('back')}
          </Button>
        </div>
      </FormSection>
    </Form>
  );
}
