import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm, useWatch } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useClientOptions, type ClientListItem } from '@/features/clients';
import { useClientPackages } from '@/features/packages';
import { useErrorCodeMessage, useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDate } from '@/shared/lib/format';
import { zonedDateTimeToDate } from '@/shared/lib/timeZone';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Dialog } from '@/shared/ui/Dialog';
import { Form } from '@/shared/ui/Form';
import { SelectField } from '@/shared/ui/SelectField';
import { TextField } from '@/shared/ui/TextField';
import { useCreateAppointment, useTrainerSlots } from './api';
import { isOverridable } from './appointmentRules';
import {
  AUTO_PACKAGE,
  createAppointmentSchema,
  DURATION_OPTIONS,
  WITHOUT_PACKAGE,
  type CreateAppointmentFormValues,
} from './appointmentSchema';
import { SlotPicker } from './SlotPicker';
import styles from './Appointments.module.css';

interface CreateAppointmentDialogProps {
  timeZone: string;
  /** Preselected day (`yyyy-MM-dd`). */
  date: string;
  /** Preselected start (`HH:mm`), e.g. from a tapped time-grid cell. */
  time?: string | undefined;
  onClose: () => void;
  /** With the practice-local date of the new appointment. */
  onCreated: (date: string) => void;
}

const clientLabel = (client: ClientListItem) => `${client.lastName}, ${client.firstName}`;

/** Trainer books an appointment for a client: with a package credit, automatically chosen, or none. */
export function CreateAppointmentDialog({
  timeZone,
  date: initialDate,
  time: initialTime,
  onClose,
  onCreated,
}: CreateAppointmentDialogProps) {
  const { t, i18n } = useTranslation('appointments');
  const translateCode = useErrorCodeMessage();
  const errorMessage = useErrorMessage();
  const create = useCreateAppointment();
  const [search, setSearch] = useState('');
  const [selectedClient, setSelectedClient] = useState<ClientListItem>();
  const [failure, setFailure] = useState<{ error: unknown; overridable: boolean }>();
  const clients = useClientOptions(search.trim());
  const { register, handleSubmit, control, setValue, formState } =
    useForm<CreateAppointmentFormValues>({
      resolver: zodResolver(createAppointmentSchema),
      defaultValues: {
        clientId: '',
        packageChoice: AUTO_PACKAGE,
        date: initialDate,
        time: initialTime ?? '',
        durationMinutes: '',
        location: '',
      },
    });
  const [clientId, packageChoice, date, time, durationValue] = useWatch({
    control,
    name: ['clientId', 'packageChoice', 'date', 'time', 'durationMinutes'],
  });
  const packages = useClientPackages(clientId);
  const usablePackages = (clientId === '' ? [] : (packages.data ?? [])).filter(
    (clientPackage) => clientPackage.status === 'Active' && clientPackage.remainingCredits > 0,
  );
  const chosenPackage = usablePackages.find((clientPackage) => clientPackage.id === packageChoice);
  const duration = chosenPackage?.sessionDurationMinutes ?? (Number(durationValue) || undefined);
  const slots = useTrainerSlots(date || undefined, duration);

  const results = clients.data?.items ?? [];
  const clientChoices =
    selectedClient && !results.some((client) => client.id === selectedClient.id)
      ? [selectedClient, ...results]
      : results;

  const submit = (allowRuleOverride: boolean) =>
    handleSubmit(async (values) => {
      setFailure(undefined);
      try {
        await create.mutateAsync({
          clientId: values.clientId,
          start: zonedDateTimeToDate(values.date, values.time, timeZone).toISOString(),
          durationMinutes: chosenPackage?.sessionDurationMinutes ?? Number(values.durationMinutes),
          clientPackageId: chosenPackage?.id ?? null,
          withoutPackage: values.packageChoice === WITHOUT_PACKAGE,
          location: values.location === '' ? null : values.location,
          allowRuleOverride,
        });
        onCreated(values.date);
      } catch (error) {
        setFailure({ error, overridable: !allowRuleOverride && isOverridable(error) });
      }
    });

  const fieldError = (message: string | undefined) =>
    message ? translateCode(message) : undefined;

  return (
    <Dialog title={t('create.title')} onClose={onClose}>
      <Form onSubmit={(event) => void submit(false)(event)}>
        <TextField
          label={t('create.searchClient')}
          type="search"
          autoComplete="off"
          value={search}
          onChange={(event) => {
            setSearch(event.target.value);
          }}
        />
        <SelectField
          label={t('fields.client')}
          error={fieldError(formState.errors.clientId?.message)}
          options={[
            { value: '', label: t('create.chooseClient') },
            ...clientChoices.map((client) => ({ value: client.id, label: clientLabel(client) })),
          ]}
          {...register('clientId', {
            onChange: (event: { target: { value: string } }) => {
              setSelectedClient(clientChoices.find((client) => client.id === event.target.value));
              setValue('packageChoice', AUTO_PACKAGE);
            },
          })}
        />
        <SelectField
          label={t('fields.package')}
          hint={
            chosenPackage
              ? undefined
              : t(`create.packageHint.${packageChoice === WITHOUT_PACKAGE ? 'none' : 'auto'}`)
          }
          disabled={clientId === ''}
          options={[
            { value: AUTO_PACKAGE, label: t('create.autoPackage') },
            ...usablePackages.map((clientPackage) => ({
              value: clientPackage.id,
              label: t('create.packageOption', {
                name: clientPackage.name,
                count: clientPackage.remainingCredits,
                minutes: clientPackage.sessionDurationMinutes,
                validUntil: clientPackage.validUntil
                  ? formatDate(clientPackage.validUntil, i18n.language)
                  : t('create.noExpiry'),
              }),
            })),
            { value: WITHOUT_PACKAGE, label: t('create.withoutPackage') },
          ]}
          {...register('packageChoice')}
        />
        {chosenPackage ? (
          <p className={styles.meta}>
            {t('create.durationFromPackage', { count: chosenPackage.sessionDurationMinutes })}
          </p>
        ) : (
          <SelectField
            label={t('fields.duration')}
            error={fieldError(formState.errors.durationMinutes?.message)}
            options={[
              { value: '', label: t('create.chooseDuration') },
              ...DURATION_OPTIONS.map((minutes) => ({
                value: String(minutes),
                label: t('minutes', { count: minutes }),
              })),
            ]}
            {...register('durationMinutes')}
          />
        )}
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
        <TextField
          label={t('fields.location')}
          maxLength={200}
          error={fieldError(formState.errors.location?.message)}
          {...register('location')}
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
              {t('override.create')}
            </Button>
          </>
        )}
        <Button type="submit" disabled={formState.isSubmitting}>
          {t('create.save')}
        </Button>
      </Form>
    </Dialog>
  );
}
