import { useId, useState } from 'react';
import { de, enGB } from 'react-day-picker/locale';
import { useTranslation } from 'react-i18next';
import { isoDateToLocal, localToIsoDate } from '@/shared/lib/calendarDate';
import { formatDate } from '@/shared/lib/format';
import { Dialog } from './Dialog';
import { CalendarIcon } from './icons';
import { Button as UiButton } from './shadcn/button';
import { Calendar } from './shadcn/calendar';
import { Label } from './shadcn/label';

interface MonthCalendarProps {
  /** Accessible name of the calendar. */
  label: string;
  /** Selected day (`yyyy-MM-dd`). */
  value?: string | undefined;
  onChange: (date: string) => void;
  /** Shown month (any day of it, `yyyy-MM-dd`); controlled together with `onMonthChange`. */
  month?: string;
  onMonthChange?: (month: string) => void;
  /** Days that get a dot (e.g. days with free times). */
  markedDays?: readonly string[];
  isDisabled?: (date: string) => boolean;
  /** Earliest month the navigation goes back to (`yyyy-MM-dd`). */
  fromMonth?: string;
}

/** An inline month calendar (Monday first, in the UI language). Dates are plain `yyyy-MM-dd` strings. */
export function MonthCalendar({
  label,
  value,
  onChange,
  month,
  onMonthChange,
  markedDays = [],
  isDisabled,
  fromMonth,
}: MonthCalendarProps) {
  const { i18n } = useTranslation();

  return (
    <div
      role="group"
      aria-label={label}
      className="glass-card w-fit max-w-full rounded-[var(--radius-lg)] p-2 sm:p-3"
    >
      <Calendar
        mode="single"
        locale={i18n.language.startsWith('en') ? enGB : de}
        weekStartsOn={1}
        selected={value ? isoDateToLocal(value) : undefined}
        onSelect={(date) => {
          if (date) onChange(localToIsoDate(date));
        }}
        {...(month === undefined ? {} : { month: isoDateToLocal(month) })}
        onMonthChange={(date) => onMonthChange?.(localToIsoDate(date))}
        {...(fromMonth === undefined ? {} : { startMonth: isoDateToLocal(fromMonth) })}
        modifiers={{ marked: markedDays.map(isoDateToLocal) }}
        {...(isDisabled === undefined
          ? {}
          : { disabled: (date: Date) => isDisabled(localToIsoDate(date)) })}
      />
    </div>
  );
}

interface DatePickerFieldProps {
  label: string;
  value: string;
  onChange: (date: string) => void;
}

/** A labelled button showing the date; opens a month calendar (bottom sheet on phones). */
export function DatePickerField({ label, value, onChange }: DatePickerFieldProps) {
  const { i18n } = useTranslation();
  const [open, setOpen] = useState(false);
  const id = useId();

  return (
    <div className="flex flex-col gap-1.5">
      <Label id={id}>{label}</Label>
      <UiButton
        variant="glass"
        aria-labelledby={`${id} ${id}-value`}
        aria-haspopup="dialog"
        className="w-full justify-between font-medium sm:w-60"
        onClick={() => {
          setOpen(true);
        }}
      >
        <span id={`${id}-value`}>{formatDate(value, i18n.language)}</span>
        <CalendarIcon aria-hidden="true" />
      </UiButton>
      {open && (
        <Dialog
          title={label}
          onClose={() => {
            setOpen(false);
          }}
        >
          <div className="flex justify-center">
            <MonthCalendar
              label={label}
              value={value}
              onChange={(date) => {
                setOpen(false);
                onChange(date);
              }}
            />
          </div>
        </Dialog>
      )}
    </div>
  );
}
