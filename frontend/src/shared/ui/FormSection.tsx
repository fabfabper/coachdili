import type { ReactNode } from 'react';

interface FormSectionProps {
  legend: string;
  children: ReactNode;
}

/** A titled group of fields within a form, on a glass card. */
export function FormSection({ legend, children }: FormSectionProps) {
  return (
    <fieldset className="glass-card m-0 flex min-w-0 flex-col gap-4 rounded-[var(--radius-lg)] p-4 sm:p-5">
      {/* Floated: the legend becomes a normal flex item instead of cutting into the border. */}
      <legend className="float-left w-full text-lg font-semibold">{legend}</legend>
      {children}
    </fieldset>
  );
}
