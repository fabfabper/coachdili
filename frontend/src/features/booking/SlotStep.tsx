import { useTranslation } from 'react-i18next';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDayHeading, formatTime } from '@/shared/lib/format';
import { addDays, toZonedDateTime } from '@/shared/lib/timeZone';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { useMySlots, type Slot } from './api';
import type { Offer } from './offer';
import styles from './Booking.module.css';

interface SlotStepProps {
  offer: Offer;
  timeZone: string;
  today: string;
  /** First day of the shown week (`yyyy-MM-dd`). */
  from: string;
  onShowWeek: (from: string) => void;
  onSelect: (start: string) => void;
}

/** Step 2: free start times of one week, grouped by day. */
export function SlotStep({ offer, timeZone, today, from, onShowWeek, onSelect }: SlotStepProps) {
  const { t, i18n } = useTranslation('booking');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const to = addDays(from, 6);
  const slots = useMySlots(from, to, offer.choice);

  const byDay = new Map<string, Slot[]>();
  for (const slot of slots.data ?? []) {
    const day = toZonedDateTime(slot.start, timeZone).date;
    byDay.set(day, [...(byDay.get(day) ?? []), slot]);
  }

  return (
    <section className={styles.section} aria-labelledby="choose-time">
      <h2 id="choose-time">{t('slots.title')}</h2>
      <nav className={styles.weekNav} aria-label={t('slots.weeks')}>
        <Button
          variant="secondary"
          disabled={from <= today}
          onClick={() => {
            const previous = addDays(from, -7);
            onShowWeek(previous < today ? today : previous);
          }}
        >
          {t('slots.previousWeek')}
        </Button>
        <Button
          variant="secondary"
          onClick={() => {
            onShowWeek(addDays(from, 7));
          }}
        >
          {t('slots.nextWeek')}
        </Button>
      </nav>
      {slots.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : slots.isError || slots.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(slots.error)}</Alert>
          <Button variant="secondary" onClick={() => void slots.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : byDay.size === 0 ? (
        <p>{t('slots.none')}</p>
      ) : (
        [...byDay].map(([day, daySlots]) => {
          const heading = formatDayHeading(day, i18n.language);
          return (
            <section key={day} className={styles.day} aria-label={heading}>
              <h3 className={styles.dayHeading}>{heading}</h3>
              <ul className={styles.slots}>
                {daySlots.map((slot) => {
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
          );
        })
      )}
    </section>
  );
}
