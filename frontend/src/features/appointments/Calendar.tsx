import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useAvailabilityWindows } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { useMediaQuery } from '@/shared/lib/useMediaQuery';
import { formatDate, formatDayHeading, todayIn } from '@/shared/lib/format';
import { addDays, isIsoDate, startOfWeek, toZonedDateTime } from '@/shared/lib/timeZone';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { CalendarView as TimeGrid } from '@/shared/ui/CalendarView';
import { DatePickerField } from '@/shared/ui/DatePicker';
import { useAppointmentsToReview, useTrainerAppointments, type Appointment } from './api';
import { AppointmentDialog, type AppointmentChange } from './AppointmentDialog';
import { inactiveStatuses, statusTone } from './appointmentRules';
import { AppointmentSummary } from './AppointmentSummary';
import { CreateAppointmentDialog } from './CreateAppointmentDialog';
import styles from './Appointments.module.css';

const views = ['day', 'week'] as const;

type CalendarView = (typeof views)[number];

const layouts = ['list', 'grid'] as const;

type Layout = (typeof layouts)[number];

type Notice = AppointmentChange | 'created';

/** Trainer calendar: a day or week as a list per day. View and date live in the URL. */
export function Calendar({ timeZone }: { timeZone: string }) {
  const { t, i18n } = useTranslation('appointments');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const [searchParams, setSearchParams] = useSearchParams();
  const today = todayIn(timeZone);
  const view: CalendarView = searchParams.get('view') === 'day' ? 'day' : 'week';
  // Desktop defaults to the time grid, phones to the list; `?layout=` overrides.
  const wide = useMediaQuery('(min-width: 64rem)');
  const requestedLayout = searchParams.get('layout');
  const layout: Layout =
    requestedLayout === 'list' || requestedLayout === 'grid'
      ? requestedLayout
      : wide
        ? 'grid'
        : 'list';
  const requestedDate = searchParams.get('date');
  const date = isIsoDate(requestedDate) ? requestedDate : today;
  const from = view === 'week' ? startOfWeek(date) : date;
  const days = view === 'week' ? Array.from({ length: 7 }, (_, i) => addDays(from, i)) : [date];
  const to = days.at(-1) ?? from;
  const appointments = useTrainerAppointments(from, to);
  // Optional decoration: the calendar still works when the windows fail to load.
  const availability = useAvailabilityWindows(from, to);
  const toReview = useAppointmentsToReview(1);
  const [selectedId, setSelectedId] = useState<string>();
  const [creating, setCreating] = useState<{ date: string; time?: string }>();
  const [notice, setNotice] = useState<Notice>();

  const show = (changes: { view?: CalendarView; date?: string; layout?: Layout }) => {
    const next = { view, date, ...changes };
    const params = new URLSearchParams();
    if (next.view === 'day') params.set('view', 'day');
    const nextLayout = changes.layout ?? requestedLayout;
    if (nextLayout === 'list' || nextLayout === 'grid') params.set('layout', nextLayout);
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
  const availableByDay = new Map<string, string[]>();
  for (const window of availability.data ?? []) {
    const start = toZonedDateTime(window.start, timeZone);
    const end = toZonedDateTime(window.end, timeZone);
    const times = `${start.time}–${end.date > start.date ? '24:00' : end.time}`;
    availableByDay.set(start.date, [...(availableByDay.get(start.date) ?? []), times]);
  }
  const pendingPayments = (appointments.data ?? []).filter(
    (appointment) => appointment.status === 'PendingPayment',
  ).length;
  const gridEvents = useMemo(
    () =>
      (appointments.data ?? []).map((appointment) => ({
        id: appointment.id,
        start: appointment.start,
        end: appointment.end,
        title: appointment.clientName,
        detail: t(`status.${appointment.status}`),
        tone: statusTone[appointment.status],
        inactive: inactiveStatuses.includes(appointment.status),
      })),
    [appointments.data, t],
  );
  const selected = appointments.data?.find((appointment) => appointment.id === selectedId);

  return (
    <>
      <div className={styles.toolbar}>
        <div className={styles.segmented} role="group" aria-label={t('calendar.layout')}>
          {layouts.map((option) => (
            <Button
              key={option}
              variant={layout === option ? 'primary' : 'secondary'}
              aria-pressed={layout === option}
              onClick={() => {
                show({ layout: option });
              }}
            >
              {t(`calendar.layouts.${option}`)}
            </Button>
          ))}
        </div>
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
        <DatePickerField
          label={t('calendar.goToDate')}
          value={date}
          onChange={(picked) => {
            show({ date: picked });
          }}
        />
        <div className={styles.actions}>
          <Button
            onClick={() => {
              setNotice(undefined);
              setCreating({ date });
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
          {layout === 'grid' ? (
            <div aria-busy={appointments.isPlaceholderData}>
              <TimeGrid
                label={t('calendar.gridLabel')}
                days={days}
                events={gridEvents}
                availability={availability.data}
                availabilityLabel={t('calendar.availableLegend')}
                timeZone={timeZone}
                today={today}
                onSelectEvent={(id) => {
                  setNotice(undefined);
                  setSelectedId(id);
                }}
                onSelectSlot={(slotDate, time) => {
                  setNotice(undefined);
                  setCreating({ date: slotDate, time });
                }}
              />
            </div>
          ) : (
            <div className={styles.days} aria-busy={appointments.isPlaceholderData}>
              {days.map((day) => {
                const dayAppointments = byDay.get(day) ?? [];
                const dayAvailable = availableByDay.get(day);
                const heading = formatDayHeading(day, i18n.language);
                return (
                  <section key={day} className={styles.day} aria-label={heading}>
                    {view === 'week' && (
                      <h3 className={styles.dayHeading}>
                        {heading}
                        {day === today && <Badge>{t('calendar.todayBadge')}</Badge>}
                      </h3>
                    )}
                    {dayAvailable && (
                      <p className={styles.available}>
                        {t('calendar.availableTimes', { times: dayAvailable.join(', ') })}
                      </p>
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
          )}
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
          date={creating.date}
          time={creating.time}
          onClose={() => {
            setCreating(undefined);
          }}
          onCreated={(createdDate) => {
            setCreating(undefined);
            setNotice('created');
            show({ date: createdDate });
          }}
        />
      )}
    </>
  );
}
