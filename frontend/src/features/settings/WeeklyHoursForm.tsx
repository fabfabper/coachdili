import { zodResolver } from '@hookform/resolvers/zod';
import { useFieldArray, useForm, type Path } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { ApiError } from '@/shared/api/ApiError';
import { useErrorCodeMessage } from '@/shared/i18n/useErrorMessage';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { FormSection } from '@/shared/ui/FormSection';
import { SelectField } from '@/shared/ui/SelectField';
import { TextField } from '@/shared/ui/TextField';
import { useUpdateAvailability, type Availability } from './api';
import {
  availabilitySchema,
  daysOfWeek,
  MAX_RULES,
  type AvailabilityFormValues,
} from './availabilitySchema';
import styles from './Availability.module.css';

export type AvailabilitySaveOutcome =
  { kind: 'saved' } | { kind: 'conflict' } | { kind: 'error'; error: unknown };

interface WeeklyHoursFormProps {
  availability: Availability;
  onOutcome: (outcome: AvailabilitySaveOutcome | undefined) => void;
}

const ruleErrorKey = /^rules\[(\d+)\]\.(dayOfWeek|startTime|endTime)$/;

/** Edits all weekly availability rules. Remount it (key = version) to start from freshly loaded values. */
export function WeeklyHoursForm({ availability, onOutcome }: WeeklyHoursFormProps) {
  const { t } = useTranslation('settings');
  const translateCode = useErrorCodeMessage();
  const update = useUpdateAvailability();
  const { control, register, handleSubmit, setError, getFieldState, formState } =
    useForm<AvailabilityFormValues>({
      resolver: zodResolver(availabilitySchema),
      defaultValues: { rules: availability.rules },
    });
  const rules = useFieldArray({ control, name: 'rules' });

  const errorFor = (path: Path<AvailabilityFormValues>) => {
    const message = getFieldState(path, formState).error?.message;
    return message ? translateCode(message) : undefined;
  };

  const dayOptions = daysOfWeek.map((day) => ({
    value: day,
    label: t(`availability.days.${day}`),
  }));

  const onSubmit = handleSubmit(async (values) => {
    onOutcome(undefined);
    try {
      // mutateAsync: saving changes the version, which remounts this form (mutate() callbacks would be dropped).
      await update.mutateAsync({ version: availability.version, rules: values.rules });
      onOutcome({ kind: 'saved' });
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        onOutcome({ kind: 'conflict' });
        return;
      }
      let applied = false;
      if (error instanceof ApiError && error.status === 400) {
        for (const [key, codes] of Object.entries(error.errors)) {
          const match = ruleErrorKey.exec(key);
          const code = codes[0];
          if (match && code !== undefined) {
            setError(`rules.${Number(match[1])}.${match[2] as 'startTime'}`, {
              type: 'server',
              message: code,
            });
            applied = true;
          }
        }
      }
      if (!applied) {
        onOutcome({ kind: 'error', error });
      }
    }
  });

  return (
    <Form onSubmit={(event) => void onSubmit(event)}>
      {rules.fields.length === 0 && <p>{t('availability.empty')}</p>}
      {rules.fields.map((field, index) => (
        <FormSection key={field.id} legend={t('availability.rule', { number: index + 1 })}>
          <div className={styles.ruleFields}>
            <SelectField
              label={t('availability.dayOfWeek')}
              options={dayOptions}
              error={errorFor(`rules.${index}.dayOfWeek`)}
              {...register(`rules.${index}.dayOfWeek`)}
            />
            <TextField
              label={t('availability.startTime')}
              type="time"
              error={errorFor(`rules.${index}.startTime`)}
              {...register(`rules.${index}.startTime`)}
            />
            <TextField
              label={t('availability.endTime')}
              type="time"
              error={errorFor(`rules.${index}.endTime`)}
              {...register(`rules.${index}.endTime`)}
            />
          </div>
          <Button
            variant="secondary"
            onClick={() => {
              rules.remove(index);
            }}
          >
            {t('availability.remove', { number: index + 1 })}
          </Button>
        </FormSection>
      ))}
      {formState.errors.rules?.root?.message !== undefined && (
        <p role="alert">{translateCode(formState.errors.rules.root.message)}</p>
      )}
      <div className={styles.actions}>
        <Button
          variant="secondary"
          disabled={rules.fields.length >= MAX_RULES}
          onClick={() => {
            const last = rules.fields.at(-1);
            rules.append({
              dayOfWeek: last?.dayOfWeek ?? 'Monday',
              startTime: '08:00',
              endTime: '12:00',
            });
          }}
        >
          {t('availability.add')}
        </Button>
        <Button type="submit" disabled={formState.isSubmitting}>
          {formState.isSubmitting ? t('saving') : t('availability.save')}
        </Button>
      </div>
    </Form>
  );
}
