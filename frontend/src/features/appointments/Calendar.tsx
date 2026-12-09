import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDate, formatDayHeading, todayIn } from '@/shared/lib/format';
import { addDays, isIsoDate, startOfWeek, toZonedDateTime } from '@/shared/lib/timeZone';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { TextField } from '@/shared/ui/TextField';
import { useAppointmentsToReview, useTrainerAppointments, type Appointment } from './api';
import { AppointmentDialog, type AppointmentChange } from './AppointmentDialog';
import { inactiveStatuses } from './appointmentRules';
import { AppointmentSummary } from './AppointmentSummary';
import { CreateAppointmentDialog } from './CreateAppointmentDialog';
import styles from './Appointments.module.css';

const views = ['day', 'week'] as const;

type CalendarView = (typeof views)[number];

type Notice = AppointmentChange | 'created';

/** Trainer calendar: a day or week as a list per day. View and date live in the URL. */
export function Calendar({ timeZone }: { timeZone: string }) {
  const { t, i18n } = useTranslation('appointments');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const [searchParams, setSearchParams] = useSearchParams();
  const today = todayIn(timeZone);
  const view: CalendarView = searchParams.get('view') === 'day' ? 'day' : 'week';
  const requestedDate = searchParams.get('date');
  const date = isIsoDate(requestedDate) ? requestedDate : today;
  const from = view === 'week' ? startOfWeek(date) : date;
  const days = view === 'week' ? Array.from({ length: 7 }, (_, i) => addDays(from, i)) : [date];
  const to = days.at(-1) ?? from;
  const appointments = useTrainerAppointments(from, to);
  const toReview = useAppointmentsToReview(1);
  const [selectedId, setSelectedId] = useState<string>();
  const [creating, setCreating] = useState(false);
  const [notice, setNotice] = useState<Notice>();

  const show = (changes: { view?: CalendarView; date?: string }) => {
    const next = { view, date, ...changes };
    const params = new URLSearchParams();
    if (next.view === 'day') params.set('view', 'day');
    if (next.date !== today) params.set('date', next.date);
    setSearchParams(params);
  };
  const step = view === 'week' ? 7 : 1;

  const byDay = new Map<string, Appointment[]>();
  for (const appointment of appointments.data ?? []) {
    // An appointment that started the evening before the range is listed on its first day.
    const day = toZonedDateTime(appointment.start, timeZone).date;
    const key = day < from ? from : day;
    byDay.set(key, [...(byDay.get(key) ?? []), appointment]);
  }
  const pendingPayments = (appointments.data ?? []).filter(
    (appointment) => appointment.status === 'PendingPayment',
  ).length;
  const selected = appointments.data?.find((appointment) => appointment.id === selectedId);

  return (
    <>
      <div className={styles.toolbar}>
        <div className={styles.segmented} role="group" aria-label={t('calendar.view')}>
          {views.map((option) => (
            <Button
              key={option}
              variant={view === option ? 'primary' : 'secondary'}
              aria-pressed={view === option}
              onClick={() => {
                show({ view: option });
              }}
            >
              {t(`calendar.${option}`)}
            </Button>
          ))}
        </div>
        <nav className={styles.segmented} aria-label={t('calendar.navigation')}>
          <Button
            variant="secondary"
            onClick={() => {
              show({ date: addDays(date, -step) });
            }}
          >
            {t(`calendar.previous.${view}`)}
          </Button>
          <Button
            variant="secondary"
            disabled={date === today}
            onClick={() => {
              show({ date: today });
            }}
          >
            {t('calendar.today')}
          </Button>
          <Button
            variant="secondary"
            onClick={() => {
              show({ date: addDays(date, step) });
            }}
          >
            {t(`calendar.next.${view}`)}
          </Button>
        </nav>
        <TextField
          label={t('calendar.goToDate')}
          type="date"
          value={date}
          onChange={(event) => {
            if (isIsoDate(event.target.value)) {
              show({ date: event.target.value });
            }
          }}
        />
        <div className={styles.actions}>
          <Button
            onClick={() => {
              setNotice(undefined);
              setCreating(true);
            }}
          >
            {t('calendar.new')}
          </Button>
          <ButtonLink variant="secondary" to={routePaths.trainerAppointmentsToReview}>
            {toReview.data
              ? t('calendar.toReviewCount', { count: toReview.data.totalCount })
              : t('calendar.toReview')}
          </ButtonLink>
        </div>
      </div>

      <h2 className={styles.range} aria-live="polite">
        {view === 'week'
          ? t('calendar.weekRange', {
              from: formatDate(from, i18n.language),
              to: formatDate(to, i18n.language),
            })
          : formatDayHeading(date, i18n.language)}
      </h2>

      {notice && <Alert tone="info">{t(`notice.${notice}`)}</Alert>}

      {appointments.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : appointments.isError ? (
        <>
          <Alert tone="error">{errorMessage(appointments.error)}</Alert>
          <Button variant="secondary" onClick={() => void appointments.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : (
        <>
          {pendingPayments > 0 && (
            <p role="status">{t('calendar.pendingPayments', { count: pendingPayments })}</p>
          )}
          <div className={styles.days} aria-busy={appointments.isPlaceholderData}>
            {days.map((day) => {
              const dayAppointments = byDay.get(day) ?? [];
              const heading = formatDayHeading(day, i18n.language);
              return (
                <section key={day} className={styles.day} aria-label={heading}>
                  {view === 'week' && (
                    <h3 className={styles.dayHeading}>
                      {heading}
                      {day === today && <Badge>{t('calendar.todayBadge')}</Badge>}
                    </h3>
                  )}
                  {dayAppointments.length === 0 ? (
                    <p className={styles.meta}>{t('calendar.empty')}</p>
                  ) : (
                    <ul className={styles.list}>
                      {dayAppointments.map((appointment) => (
                        <li
                          key={appointment.id}
                          className={
                            inactiveStatuses.includes(appointment.status)
                              ? `${styles.item} ${styles.inactive}`
                              : styles.item
                          }
                        >
                          <button
                            type="button"
                            className={styles.cardButton}
                            onClick={() => {
                              setNotice(undefined);
                              setSelectedId(appointment.id);
                            }}
                          >
                            <AppointmentSummary appointment={appointment} timeZone={timeZone} />
                          </button>
                        </li>
                      ))}
                    </ul>
                  )}
                </section>
              );
            })}
          </div>
        </>
      )}

      {selected && (
        <AppointmentDialog
          key={selected.id}
          appointment={selected}
          timeZone={timeZone}
          onClose={() => {
            setSelectedId(undefined);
          }}
          onChanged={(change) => {
            setSelectedId(undefined);
            setNotice(change);
          }}
        />
      )}
      {creating && (
        <CreateAppointmentDialog
          timeZone={timeZone}
          date={date}
          onClose={() => {
            setCreating(false);
          }}
          onCreated={(createdDate) => {
            setCreating(false);
            setNotice('created');
            show({ date: createdDate });
          }}
        />
      )}
    </>
  );
}
