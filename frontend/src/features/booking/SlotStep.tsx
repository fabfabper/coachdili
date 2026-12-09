import { useTranslation } from 'react-i18next';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { endOfMonth, startOfMonth } from '@/shared/lib/calendarDate';
import { formatDayHeading, formatTime } from '@/shared/lib/format';
import { toZonedDateTime } from '@/shared/lib/timeZone';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { MonthCalendar } from '@/shared/ui/DatePicker';
import { useMySlots, type Slot } from './api';
import type { Offer } from './offer';
import styles from './Booking.module.css';

interface SlotStepProps {
  offer: Offer;
  timeZone: string;
  today: string;
  /** Any day of the shown month (`yyyy-MM-dd`), not before today. */
  month: string;
  /** Chosen day; defaults to the first day with free times. */
  day: string | undefined;
  onMonthChange: (month: string) => void;
  onSelectDay: (day: string) => void;
  onSelect: (start: string) => void;
}

/** Step 2: a month calendar (days with free times marked, others disabled) and the free times of the chosen day. */
export function SlotStep({
  offer,
  timeZone,
  today,
  month,
  day,
  onMonthChange,
  onSelectDay,
  onSelect,
}: SlotStepProps) {
  const { t, i18n } = useTranslation('booking');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const monthStart = startOfMonth(month);
  const from = monthStart < today ? today : monthStart;
  const slots = useMySlots(from, endOfMonth(month), offer.choice);

  const byDay = new Map<string, Slot[]>();
  for (const slot of slots.data ?? []) {
    const slotDay = toZonedDateTime(slot.start, timeZone).date;
    byDay.set(slotDay, [...(byDay.get(slotDay) ?? []), slot]);
  }
  const availableDays = [...byDay.keys()];
  const shownDay = day !== undefined && byDay.has(day) ? day : availableDays[0];
  const daySlots = shownDay === undefined ? [] : (byDay.get(shownDay) ?? []);

  return (
    <section className={styles.section} aria-labelledby="choose-time">
      <h2 id="choose-time">{t('slots.title')}</h2>
      <MonthCalendar
        label={t('slots.calendar')}
        value={shownDay}
        onChange={onSelectDay}
        month={monthStart}
        onMonthChange={onMonthChange}
        fromMonth={startOfMonth(today)}
        markedDays={availableDays}
        isDisabled={(date) => !byDay.has(date)}
      />
      {slots.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : slots.isError || slots.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(slots.error)}</Alert>
          <Button variant="secondary" onClick={() => void slots.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : shownDay === undefined ? (
        <p>{t('slots.noneInMonth')}</p>
      ) : (
        <section className={styles.day} aria-label={formatDayHeading(shownDay, i18n.language)}>
          <h3 className={styles.dayHeading}>{formatDayHeading(shownDay, i18n.language)}</h3>
          <ul className={styles.slots}>
            {daySlots.map((slot) => {
              const heading = formatDayHeading(shownDay, i18n.language);
              const time = formatTime(slot.start, i18n.language, timeZone);
              return (
                <li key={slot.start}>
                  <button
                    type="button"
                    className={styles.slot}
                    aria-label={t('slots.choose', { day: heading, time })}
                    onClick={() => {
                      onSelect(slot.start);
                    }}
                  >
                    {time}
                  </button>
                </li>
              );
            })}
          </ul>
        </section>
      )}
    </section>
  );
}
