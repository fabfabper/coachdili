import type { UseQueryResult } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { toZonedDateTime } from '@/shared/lib/timeZone';
import { Alert } from '@/shared/ui/Alert';
import type { Slot } from './api';
import styles from './Appointments.module.css';

interface SlotPickerProps {
  slots: UseQueryResult<Slot[] | undefined>;
  timeZone: string;
  /** `HH:mm` of the chosen start, to mark the matching slot. */
  selectedTime: string;
  onSelect: (time: string) => void;
}

/** Free start times of one day as tappable buttons; the trainer may still type any other time. */
export function SlotPicker({ slots, timeZone, selectedTime, onSelect }: SlotPickerProps) {
  const { t } = useTranslation('appointments');
  const errorMessage = useErrorMessage();

  if (slots.fetchStatus === 'idle' && slots.isPending) {
    return null;
  }
  if (slots.isPending) {
    return <p role="status">{t('slots.loading')}</p>;
  }
  if (slots.isError || slots.data === undefined) {
    return <Alert tone="error">{errorMessage(slots.error)}</Alert>;
  }
  if (slots.data.length === 0) {
    return <p className={styles.meta}>{t('slots.none')}</p>;
  }
  return (
    <ul className={styles.slots} aria-label={t('slots.label')}>
      {slots.data.map((slot) => {
        const time = toZonedDateTime(slot.start, timeZone).time;
        return (
          <li key={slot.start}>
            <button
              type="button"
              className={styles.slot}
              aria-pressed={time === selectedTime}
              onClick={() => {
                onSelect(time);
              }}
            >
              {time}
            </button>
          </li>
        );
      })}
    </ul>
  );
}
