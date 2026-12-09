import { useEffect, useId, useRef, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Button } from './Button';
import styles from './Dialog.module.css';

interface DialogProps {
  title: string;
  /** Called for the close button and Escape. The parent unmounts the dialog. */
  onClose: () => void;
  children: ReactNode;
}

/**
 * Modal dialog on the native `<dialog>` element: `showModal()` traps focus, makes the page inert and closes on
 * Escape. Render it only while it is open. Full screen on phones, centred on larger screens.
 */
export function Dialog({ title, onClose, children }: DialogProps) {
  const { t } = useTranslation();
  const ref = useRef<HTMLDialogElement>(null);
  const headingId = useId();

  useEffect(() => {
    const dialog = ref.current;
    if (dialog && !dialog.open) {
      dialog.showModal();
    }
    return () => {
      dialog?.close();
    };
  }, []);

  return (
    <dialog
      ref={ref}
      aria-labelledby={headingId}
      className={styles.dialog}
      onCancel={(event) => {
        // Escape: let React unmount the dialog instead of the browser closing it behind our back.
        event.preventDefault();
        onClose();
      }}
    >
      <div className={styles.header}>
        <h2 id={headingId} className={styles.title}>
          {title}
        </h2>
        <Button variant="secondary" className={styles.close} onClick={onClose}>
          {t('close')}
        </Button>
      </div>
      <div className={styles.body}>{children}</div>
    </dialog>
  );
}
