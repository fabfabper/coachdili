import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm, type Path } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { ApiError } from '@/shared/api/ApiError';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { applyServerErrors } from '@/shared/lib/forms';
import { formatDateTime } from '@/shared/lib/format';
import { zonedDateTimeToDate } from '@/shared/lib/timeZone';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { FormSection } from '@/shared/ui/FormSection';
import { TextField } from '@/shared/ui/TextField';
import { useCreateTimeOff, useDeleteTimeOff, useUpcomingTimeOffs, type TimeOff } from './api';
import { timeOffBounds, timeOffSchema, type TimeOffFormValues } from './availabilitySchema';
import styles from './Availability.module.css';

interface TimeOffSectionProps {
  /** The practice time zone: entered times are interpreted in it. */
  timeZone: string;
}

const emptyForm: TimeOffFormValues = {
  startDate: '',
  startTime: '',
  endDate: '',
  endTime: '',
  reason: '',
};

// API field → form field for 400 errors.
const serverFields = { start: 'startDate', end: 'endDate', reason: 'reason' } as const;

/** Renames the API's validation error keys to the form fields that produce them. */
function remapErrors(error: unknown): unknown {
  if (!(error instanceof ApiError) || error.status !== 400) {
    return error;
  }
  const errors: Record<string, string[]> = {};
  for (const [field, codes] of Object.entries(error.errors)) {
    errors[field in serverFields ? serverFields[field as keyof typeof serverFields] : field] =
      codes;
  }
  return new ApiError(error.status, { code: error.code, errors });
}

/** Upcoming time off (list + delete) and a form to add one. */
export function TimeOffSection({ timeZone }: TimeOffSectionProps) {
  const { t, i18n } = useTranslation('settings');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const translateCode = useErrorCodeMessage();
  const timeOffs = useUpcomingTimeOffs();
  const create = useCreateTimeOff();
  const remove = useDeleteTimeOff();
  const [notice, setNotice] = useState<
    { kind: 'added' | 'deleted' } | { kind: 'error'; error: unknown }
  >();
  const { register, handleSubmit, setError, reset, getFieldState, formState } =
    useForm<TimeOffFormValues>({ resolver: zodResolver(timeOffSchema), defaultValues: emptyForm });

  const errorFor = (path: Path<TimeOffFormValues>) => {
    const message = getFieldState(path, formState).error?.message;
    return message ? translateCode(message) : undefined;
  };

  const format = (iso: string) => formatDateTime(iso, i18n.language, timeZone);
  const describe = (timeOff: TimeOff) =>
    t('timeOff.range', { start: format(timeOff.start), end: format(timeOff.end) });

  const onSubmit = handleSubmit(async (values) => {
    setNotice(undefined);
    const { start, end } = timeOffBounds(values);
    try {
      await create.mutateAsync({
        start: zonedDateTimeToDate(start.date, start.time, timeZone).toISOString(),
        end: zonedDateTimeToDate(end.date, end.time, timeZone).toISOString(),
        reason: values.reason === '' ? null : values.reason,
      });
      reset(emptyForm);
      setNotice({ kind: 'added' });
    } catch (error) {
      if (!applyServerErrors(remapErrors(error), setError, Object.values(serverFields))) {
        setNotice({ kind: 'error', error });
      }
    }
  });

  return (
    <section className={styles.section} aria-labelledby="time-off-heading">
      <h2 id="time-off-heading">{t('timeOff.title')}</h2>
      <p>{t('timeOff.intro')}</p>

      {timeOffs.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : timeOffs.isError || timeOffs.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(timeOffs.error)}</Alert>
          <Button variant="secondary" onClick={() => void timeOffs.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : timeOffs.data.items.length === 0 ? (
        <p>{t('timeOff.empty')}</p>
      ) : (
        <ul className={styles.list} aria-label={t('timeOff.listLabel')}>
          {timeOffs.data.items.map((timeOff) => (
            <li key={timeOff.id} className={styles.card}>
              <span>{describe(timeOff)}</span>
              {timeOff.reason !== null && <span className={styles.cardMeta}>{timeOff.reason}</span>}
              <Button
                variant="secondary"
                disabled={remove.isPending}
                aria-label={t('timeOff.deleteLabel', { range: describe(timeOff) })}
                onClick={() => {
                  setNotice(undefined);
                  remove.mutate(timeOff.id, {
                    onSuccess: () => {
                      setNotice({ kind: 'deleted' });
                    },
                    onError: (error) => {
                      setNotice({ kind: 'error', error });
                    },
                  });
                }}
              >
                {t('timeOff.delete')}
              </Button>
            </li>
          ))}
        </ul>
      )}

      <Form onSubmit={(event) => void onSubmit(event)}>
        <FormSection legend={t('timeOff.add')}>
          <p>{t('timeOff.wholeDaysHint', { timeZone })}</p>
          <div className={styles.ruleFields}>
            <TextField
              label={t('timeOff.startDate')}
              type="date"
              error={errorFor('startDate')}
              {...register('startDate')}
            />
            <TextField
              label={t('timeOff.startTime')}
              type="time"
              error={errorFor('startTime')}
              {...register('startTime')}
            />
          </div>
          <div className={styles.ruleFields}>
            <TextField
              label={t('timeOff.endDate')}
              type="date"
              error={errorFor('endDate')}
              {...register('endDate')}
            />
            <TextField
              label={t('timeOff.endTime')}
              type="time"
              error={errorFor('endTime')}
              {...register('endTime')}
            />
          </div>
          <TextField
            label={t('timeOff.reason')}
            hint={t('timeOff.reasonHelp')}
            maxLength={200}
            error={errorFor('reason')}
            {...register('reason')}
          />
          <Button type="submit" disabled={formState.isSubmitting}>
            {formState.isSubmitting ? t('saving') : t('timeOff.save')}
          </Button>
        </FormSection>
      </Form>

      {notice?.kind === 'added' && <Alert tone="info">{t('timeOff.added')}</Alert>}
      {notice?.kind === 'deleted' && <Alert tone="info">{t('timeOff.deleted')}</Alert>}
      {notice?.kind === 'error' && <Alert tone="error">{errorMessage(notice.error)}</Alert>}
    </section>
  );
}
