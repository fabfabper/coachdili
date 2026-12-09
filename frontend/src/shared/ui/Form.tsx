import type { FormHTMLAttributes } from 'react';

/** Single-column form layout. Validation messages come from zod, so the browser's are switched off. */
export function Form(props: FormHTMLAttributes<HTMLFormElement>) {
  return <form noValidate className="flex w-full flex-col gap-4 sm:max-w-md" {...props} />;
}
