interface FieldMessagesProps {
  hintId: string;
  errorId: string;
  hint?: string | undefined;
  error?: string | undefined;
}

/** Hint and error below a form control (referenced via aria-describedby). */
export function FieldMessages({ hintId, errorId, hint, error }: FieldMessagesProps) {
  return (
    <>
      {hint && (
        <p id={hintId} className="text-sm text-muted-foreground">
          {hint}
        </p>
      )}
      {error && (
        <p id={errorId} className="text-sm font-medium text-destructive">
          {error}
        </p>
      )}
    </>
  );
}
