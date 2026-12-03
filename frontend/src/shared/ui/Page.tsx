import { useId, type ReactNode } from 'react';

interface PageProps {
  title: string;
  children?: ReactNode;
}

/** Content of a routed page: a labelled section with the page's single h1. */
export function Page({ title, children }: PageProps) {
  const headingId = useId();
  return (
    <section aria-labelledby={headingId}>
      <h1 id={headingId}>{title}</h1>
      {children}
    </section>
  );
}
