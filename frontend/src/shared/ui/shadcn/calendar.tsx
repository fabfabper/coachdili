import { ChevronLeftIcon, ChevronRightIcon } from 'lucide-react';
import type * as React from 'react';
import { DayPicker, getDefaultClassNames } from 'react-day-picker';
import { cn } from '@/shared/lib/cn';
import { buttonVariants } from './button';

// shadcn/ui Calendar (react-day-picker), restyled for the theme: round day cells, accent for the selection, a dot
// under days with the `marked` modifier. 44px day cells (tap targets) on phones.
function Calendar({
  className,
  classNames,
  showOutsideDays = true,
  ...props
}: React.ComponentProps<typeof DayPicker>) {
  const defaults = getDefaultClassNames();

  return (
    <DayPicker
      showOutsideDays={showOutsideDays}
      className={cn('w-fit max-w-full [--cell-size:2.75rem] lg:[--cell-size:2.5rem]', className)}
      classNames={{
        root: cn('w-fit', defaults.root),
        months: cn('relative flex flex-col gap-4', defaults.months),
        month: cn('flex w-full flex-col gap-3', defaults.month),
        nav: cn(
          'absolute inset-x-0 top-0 flex w-full items-center justify-between gap-1',
          defaults.nav,
        ),
        button_previous: cn(
          buttonVariants({ variant: 'ghost', size: 'icon' }),
          'size-(--cell-size) aria-disabled:opacity-40',
          defaults.button_previous,
        ),
        button_next: cn(
          buttonVariants({ variant: 'ghost', size: 'icon' }),
          'size-(--cell-size) aria-disabled:opacity-40',
          defaults.button_next,
        ),
        month_caption: cn(
          'flex h-(--cell-size) w-full items-center justify-center px-(--cell-size)',
          defaults.month_caption,
        ),
        caption_label: cn('text-base font-semibold select-none', defaults.caption_label),
        month_grid: 'w-full border-collapse',
        weekdays: cn('flex', defaults.weekdays),
        weekday: cn(
          'flex-1 text-[0.8rem] font-medium text-muted-foreground select-none',
          defaults.weekday,
        ),
        week: cn('mt-1 flex w-full', defaults.week),
        day: cn('relative aspect-square h-full w-full p-0 text-center select-none', defaults.day),
        today: cn('font-bold text-primary', defaults.today),
        outside: cn('text-muted-foreground/60', defaults.outside),
        disabled: cn('text-muted-foreground/45', defaults.disabled),
        hidden: cn('invisible', defaults.hidden),
        ...classNames,
      }}
      components={{
        Chevron: ({ orientation, className: chevronClassName, ...chevronProps }) =>
          orientation === 'left' ? (
            <ChevronLeftIcon className={cn('size-5', chevronClassName)} {...chevronProps} />
          ) : (
            <ChevronRightIcon className={cn('size-5', chevronClassName)} {...chevronProps} />
          ),
        DayButton: ({ className: dayClassName, modifiers, day, ...buttonProps }) => (
          <button
            data-day={day.date.toDateString()}
            className={cn(
              'relative flex size-(--cell-size) cursor-pointer items-center justify-center rounded-full text-base tabular-nums transition-colors outline-none hover:bg-primary/12 focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-default disabled:hover:bg-transparent',
              modifiers.marked &&
                'font-semibold after:absolute after:bottom-1 after:size-1.5 after:rounded-full after:bg-primary',
              modifiers.selected &&
                'bg-[linear-gradient(180deg,var(--color-primary),var(--color-primary-strong))] text-primary-foreground after:bg-primary-foreground hover:bg-primary',
              dayClassName,
            )}
            {...buttonProps}
          />
        ),
      }}
      {...props}
    />
  );
}

export { Calendar };
