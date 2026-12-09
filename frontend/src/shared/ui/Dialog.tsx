import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { XIcon } from './icons';
import { Button as UiButton } from './shadcn/button';
import { DialogContent, DialogTitle, Dialog as UiDialog } from './shadcn/dialog';

interface DialogProps {
  title: string;
  /** Called for the close button, Escape and a tap outside. The parent unmounts the dialog. */
  onClose: () => void;
  children: ReactNode;
}

/**
 * Modal dialog (Radix via shadcn/ui: focus trap, inert page, Escape). A bottom sheet on phones, centred on larger
 * screens. Render it only while it is open.
 */
export function Dialog({ title, onClose, children }: DialogProps) {
  const { t } = useTranslation();

  return (
    <UiDialog
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      {/* No description element: the content itself describes the dialog. */}
      <DialogContent aria-describedby={undefined}>
        <div
          aria-hidden="true"
          className="mx-auto h-1.5 w-10 shrink-0 rounded-full bg-foreground/20 sm:hidden"
        />
        <div className="flex items-center justify-between gap-3">
          <DialogTitle>{title}</DialogTitle>
          <UiButton variant="glass" size="icon" aria-label={t('close')} onClick={onClose}>
            <XIcon aria-hidden="true" />
          </UiButton>
        </div>
        <div className="flex flex-col gap-4">{children}</div>
      </DialogContent>
    </UiDialog>
  );
}
