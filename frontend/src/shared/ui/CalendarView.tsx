import { useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { cn } from '@/shared/lib/cn';
import { intlLocale } from '@/shared/lib/format';
import { layoutDay, visibleHours } from '@/shared/lib/timeGrid';
import { isoDateToLocal } from '@/shared/lib/calendarDate';
import { toZonedDateTime } from '@/shared/lib/timeZone';

export interface CalendarEvent {
  id: string;
  /** ISO instants. */
  start: string;
  end: string;
  title: string;
  detail?: string | undefined;
  tone: 'neutral' | 'success' | 'warning' | 'muted';
  /** Cancelled etc.: shown muted and struck through. */
  inactive?: boolean;
}

interface CalendarViewProps {
  /** Accessible name of the grid. */
  label: string;
  /** Consecutive days (`yyyy-MM-dd`), one column each. */
  days: readonly string[];
  events: readonly CalendarEvent[];
  /** All times are shown in this (practice) time zone. */
  timeZone: string;
  /** `yyyy-MM-dd` in the time zone, for the highlight and the now-line. */
  today: string;
  onSelectEvent: (id: string) => void;
  /** Tapping a free cell; `time` is `HH:mm` of the cell start. */
  onSelectSlot?: (date: string, time: string) => void;
  slotMinutes?: number;
  /** Periods in which the trainer is available (ISO instants), drawn as a tinted background behind the events. */
  availability?: readonly { start: string; end: string }[];
  /** Legend text for the availability tint; shown below the grid when given. */
  availabilityLabel?: string;
}

const DEFAULT_HOURS = { from: 7, to: 20 };
const MINUTE = 60_000;

const toneClasses: Record<CalendarEvent['tone'], string> = {
  neutral: 'border-primary bg-[color-mix(in_srgb,var(--color-primary)_16%,var(--card-tint))]',
  success: 'border-success bg-[color-mix(in_srgb,var(--color-success)_16%,var(--card-tint))]',
  warning: 'border-warning bg-[color-mix(in_srgb,var(--color-warning)_18%,var(--card-tint))]',
  muted: 'border-border bg-[color-mix(in_srgb,var(--color-surface)_70%,transparent)]',
};

const pad = (value: number) => String(value).padStart(2, '0');
const hhmm = (minutes: number) => `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`;

/**
 * A simple day/week time grid (no library): one column per day, wall-clock rows in the practice time zone,
 * overlapping events side by side, a now-line, free cells as "new appointment" buttons. Scrolls vertically;
 * opens at the first event or the start of the working day.
 */
export function CalendarView({
  label,
  days,
  events,
  timeZone,
  today,
  onSelectEvent,
  onSelectSlot,
  slotMinutes = 30,
  availability = [],
  availabilityLabel,
}: CalendarViewProps) {
  const { t, i18n } = useTranslation();
  const scrollRef = useRef<HTMLDivElement>(null);
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const timer = setInterval(() => {
      setNow(Date.now());
    }, MINUTE);
    return () => {
      clearInterval(timer);
    };
  }, []);

  const columns = useMemo(() => {
    const windows = availability.map((window, index) => ({ ...window, id: String(index) }));
    return days.map((day) => ({
      day,
      placed: layoutDay(events, day, timeZone),
      available: layoutDay(windows, day, timeZone),
    }));
  }, [days, events, availability, timeZone]);
  const hours = visibleHours(
    columns.flatMap((column) => [...column.placed, ...column.available]),
    DEFAULT_HOURS,
  );
  const hourCount = hours.to - hours.from;
  const firstMinute = Math.min(
    DEFAULT_HOURS.from * 60,
    ...columns.flatMap((column) =>
      [...column.placed, ...column.available].map((entry) => entry.startMinute),
    ),
  );

  // Open at the working day (or the earliest event); only when the shown days change.
  const daysKey = days.join();
  useEffect(() => {
    const container = scrollRef.current;
    const hourRow = container?.querySelector<HTMLElement>('[data-hour]');
    if (container && hourRow) {
      container.scrollTop = Math.max(
        0,
        (firstMinute / 60 - hours.from - 0.5) * hourRow.offsetHeight,
      );
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [daysKey]);

  const locale = intlLocale(i18n.language);
  const weekday = new Intl.DateTimeFormat(locale, { weekday: 'short' });
  const dayOfMonth = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'numeric' });
  const fullDay = new Intl.DateTimeFormat(locale, { dateStyle: 'full' });
  const timeOf = (iso: string) => toZonedDateTime(iso, timeZone).time;
  const nowWallClock = toZonedDateTime(new Date(now).toISOString(), timeZone);
  const nowMinute = Number(nowWallClock.time.slice(0, 2)) * 60 + Number(nowWallClock.time.slice(3));
  const top = (minute: number) => `calc(${(minute / 60 - hours.from).toString()} * var(--hour))`;
  const gridColumns = {
    gridTemplateColumns: `3.25rem repeat(${days.length.toString()}, minmax(0, 1fr))`,
  };
  const slots = Array.from(
    { length: (hourCount * 60) / slotMinutes },
    (_, index) => hours.from * 60 + index * slotMinutes,
  );

  return (
    <div
      role="group"
      aria-label={label}
      className="glass-card overflow-hidden rounded-[var(--radius-lg)] [--hour:5.5rem] lg:[--hour:4rem]"
    >
      <div
        className="grid border-b border-[var(--card-border)] bg-[var(--card-tint)] text-sm"
        style={gridColumns}
      >
        <span aria-hidden="true" />
        {days.map((day) => {
          const date = isoDateToLocal(day);
          return (
            <span
              key={day}
              className={cn(
                'flex flex-col items-center py-2 leading-tight',
                day === today && 'font-bold text-primary',
              )}
            >
              <span className="text-xs uppercase">{weekday.format(date)}</span>
              <span>{dayOfMonth.format(date)}</span>
            </span>
          );
        })}
      </div>

      <div ref={scrollRef} className="max-h-[70dvh] overflow-y-auto overscroll-contain">
        <div className="grid" style={gridColumns}>
          <div aria-hidden="true">
            {Array.from({ length: hourCount }, (_, index) => (
              <div
                key={index}
                data-hour
                className="h-(--hour) pe-2 text-end text-xs text-muted-foreground tabular-nums"
              >
                <span className="relative -top-2">
                  {index === 0 ? '' : `${pad(hours.from + index)}:00`}
                </span>
              </div>
            ))}
          </div>

          {columns.map(({ day, placed, available }) => {
            const dayName = fullDay.format(isoDateToLocal(day));
            return (
              <div
                key={day}
                role="group"
                aria-label={dayName}
                className="relative border-s border-[var(--card-border)]"
                style={{ height: `calc(${hourCount.toString()} * var(--hour))` }}
              >
                {slots.map((minute) => (
                  <button
                    key={minute}
                    type="button"
                    disabled={!onSelectSlot}
                    aria-label={t('calendarView.newAt', { day: dayName, time: hhmm(minute) })}
                    className={cn(
                      'block w-full cursor-pointer border-[var(--card-border)] outline-none hover:bg-primary/8 focus-visible:bg-primary/12 focus-visible:ring-2 focus-visible:ring-ring/50 focus-visible:ring-inset disabled:cursor-default disabled:hover:bg-transparent',
                      minute % 60 === 0
                        ? 'border-t'
                        : 'border-t border-dashed border-t-[color-mix(in_srgb,var(--card-border)_50%,transparent)]',
                    )}
                    style={{ height: `calc(var(--hour) * ${(slotMinutes / 60).toString()})` }}
                    onClick={() => onSelectSlot?.(day, hhmm(minute))}
                  />
                ))}

                {available.map(({ item, startMinute, endMinute }) => (
                  <div
                    key={item.id}
                    aria-hidden="true"
                    data-available
                    className="pointer-events-none absolute inset-x-0 border-s-2 border-available bg-[color-mix(in_srgb,var(--color-available)_14%,transparent)]"
                    style={{
                      top: top(startMinute),
                      height: `calc(${((endMinute - startMinute) / 60).toString()} * var(--hour))`,
                    }}
                  />
                ))}

                {placed.map(({ item, startMinute, endMinute, column, columns: count }) => (
                  <button
                    key={item.id}
                    type="button"
                    className={cn(
                      'absolute flex cursor-pointer flex-col overflow-hidden rounded-[var(--radius-sm)] border border-s-4 px-1.5 py-1 text-start text-xs leading-tight text-foreground shadow-[var(--card-shadow)] outline-none hover:brightness-105 focus-visible:ring-[3px] focus-visible:ring-ring/50 lg:text-sm',
                      toneClasses[item.tone],
                      item.inactive && 'text-muted-foreground opacity-75',
                    )}
                    style={{
                      top: top(startMinute),
                      height: `calc(${((endMinute - startMinute) / 60).toString()} * var(--hour) - 2px)`,
                      left: `calc(${((column / count) * 100).toString()}% + 2px)`,
                      width: `calc(${(100 / count).toString()}% - 4px)`,
                    }}
                    onClick={() => {
                      onSelectEvent(item.id);
                    }}
                  >
                    <span className="truncate font-semibold tabular-nums">
                      {timeOf(item.start)}–{timeOf(item.end)}
                    </span>
                    <span className={cn('truncate font-medium', item.inactive && 'line-through')}>
                      {item.title}
                    </span>
                    {item.detail && (
                      <span className="truncate text-muted-foreground">{item.detail}</span>
                    )}
                  </button>
                ))}

                {day === today && nowMinute >= hours.from * 60 && nowMinute <= hours.to * 60 && (
                  <div
                    aria-hidden="true"
                    className="pointer-events-none absolute inset-x-0 z-10 h-0.5 bg-destructive before:absolute before:-top-1 before:-left-1 before:size-2.5 before:rounded-full before:bg-destructive"
                    style={{ top: top(nowMinute) }}
                  />
                )}
              </div>
            );
          })}
        </div>
      </div>
      {availabilityLabel && (
        <p className="m-0 flex items-center gap-2 border-t border-[var(--card-border)] px-3 py-2 text-xs text-muted-foreground">
          <span
            aria-hidden="true"
            className="inline-block size-3 rounded-[2px] border-s-2 border-available bg-[color-mix(in_srgb,var(--color-available)_14%,transparent)]"
          />
          {availabilityLabel}
        </p>
      )}
    </div>
  );
}
