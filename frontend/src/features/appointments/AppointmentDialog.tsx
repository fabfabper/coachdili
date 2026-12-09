import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDateTime, formatTime } from '@/shared/lib/format';
import { trainerClientPath } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Dialog } from '@/shared/ui/Dialog';
import { useAppointmentAction, type Appointment, type AppointmentAction } from './api';
import { durationMinutes, hasStarted } from './appointmentRules';
import { AppointmentStatusBadge } from './AppointmentStatusBadge';
import { CancelForm } from './CancelForm';
import { RescheduleForm } from './RescheduleForm';
import styles from './Appointments.module.css';

export type AppointmentChange = AppointmentAction['kind'] | 'reschedule';

interface AppointmentDialogProps {
  appointment: Appointment;
  timeZone: string;
  onClose: () => void;
  /** After a successful change; the parent closes the dialog and shows a notice. */
  onChanged: (change: AppointmentChange) => void;
}

/** Details of one appointment and the trainer's actions for its current status. */
export function AppointmentDialog({
  appointment,
  timeZone,
  onClose,
  onChanged,
}: AppointmentDialogProps) {
  const { t, i18n } = useTranslation('appointments');
  const errorMessage = useErrorMessage();
  const action = useAppointmentAction();
  const [mode, setMode] = useState<'details' | 'reschedule' | 'cancel'>('details');

  const run = (kind: 'complete' | 'noShow') => {
    action.mutate(
      { appointment, action: { kind } },
      {
        onSuccess: () => {
          onChanged(kind);
        },
      },
    );
  };

  const format = (iso: string) => formatDateTime(iso, i18n.language, timeZone);
  const { status } = appointment;
  const started = hasStarted(appointment);

  return (
    <Dialog title={t('dialog.title')} onClose={onClose}>
      <dl className={styles.details}>
        <dt>{t('fields.client')}</dt>
        <dd>
          <Link to={trainerClientPath(appointment.clientId)}>{appointment.clientName}</Link>
        </dd>
        <dt>{t('fields.when')}</dt>
        <dd>
          {t('timeRange', {
            start: format(appointment.start),
            end: formatTime(appointment.end, i18n.language, timeZone),
          })}
        </dd>
        <dt>{t('fields.duration')}</dt>
        <dd>{t('minutes', { count: durationMinutes(appointment) })}</dd>
        <dt>{t('fields.package')}</dt>
        <dd>{appointment.packageName ?? t('withoutPackage')}</dd>
        <dt>{t('fields.status')}</dt>
        <dd>
          <AppointmentStatusBadge status={status} />
        </dd>
        {appointment.location !== null && (
          <>
            <dt>{t('fields.location')}</dt>
            <dd>{appointment.location}</dd>
          </>
        )}
        <dt>{t('fields.bookedBy')}</dt>
        <dd>{t(`party.${appointment.bookedBy}`)}</dd>
        {appointment.cancelledAt !== null && (
          <>
            <dt>{t('fields.cancelled')}</dt>
            <dd>
              {t('dialog.cancelledBy', {
                date: format(appointment.cancelledAt),
                party: appointment.cancelledBy ? t(`party.${appointment.cancelledBy}`) : '',
              })}
            </dd>
          </>
        )}
        {appointment.cancellationReason !== null && (
          <>
            <dt>{t('fields.reason')}</dt>
            <dd>{appointment.cancellationReason}</dd>
          </>
        )}
      </dl>

      {status === 'PendingPayment' && appointment.holdExpiresAt !== null && (
        <Alert tone="info">
          {t('dialog.pendingPayment', { time: format(appointment.holdExpiresAt) })}
        </Alert>
      )}

      {mode === 'reschedule' && (
        <RescheduleForm
          appointment={appointment}
          timeZone={timeZone}
          onDone={() => {
            onChanged('reschedule');
          }}
          onBack={() => {
            setMode('details');
          }}
        />
      )}

      {mode === 'cancel' && (
        <CancelForm
          appointment={appointment}
          onDone={onChanged}
          onBack={() => {
            setMode('details');
          }}
        />
      )}

      {mode === 'details' && (
        <>
          {action.isError && <Alert tone="error">{errorMessage(action.error)}</Alert>}
          <div className={styles.actions}>
            {status === 'Scheduled' && started && (
              <>
                <Button
                  disabled={action.isPending}
                  onClick={() => {
                    run('complete');
                  }}
                >
                  {t('actions.complete')}
                </Button>
                <Button
                  variant="secondary"
                  disabled={action.isPending}
                  onClick={() => {
                    run('noShow');
                  }}
                >
                  {t('actions.noShow')}
                </Button>
              </>
            )}
            {status === 'Completed' && (
              <Button
                variant="secondary"
                disabled={action.isPending}
                onClick={() => {
                  run('noShow');
                }}
              >
                {t('actions.correctToNoShow')}
              </Button>
            )}
            {status === 'NoShow' && (
              <Button
                variant="secondary"
                disabled={action.isPending}
                onClick={() => {
                  run('complete');
                }}
              >
                {t('actions.correctToCompleted')}
              </Button>
            )}
            {status === 'Scheduled' && (
              <>
                <Button
                  variant="secondary"
                  onClick={() => {
                    setMode('reschedule');
                  }}
                >
                  {t('actions.reschedule')}
                </Button>
                <Button
                  variant="secondary"
                  onClick={() => {
                    setMode('cancel');
                  }}
                >
                  {t('actions.cancel')}
                </Button>
              </>
            )}
          </div>
        </>
      )}
    </Dialog>
  );
}
