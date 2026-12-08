import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDate, formatMoney } from '@/shared/lib/format';
import { Alert } from '@/shared/ui/Alert';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { Form } from '@/shared/ui/Form';
import { TextField } from '@/shared/ui/TextField';
import {
  useCancelClientPackage,
  useExtendClientPackage,
  type ClientPackage,
  type ClientPackageStatus,
} from './api';
import styles from './Packages.module.css';

const statusTone: Record<ClientPackageStatus, 'success' | 'warning' | 'muted'> = {
  Active: 'success',
  Exhausted: 'muted',
  Expired: 'warning',
  Cancelled: 'muted',
};

interface ClientPackageCardProps {
  clientPackage: ClientPackage;
  onChanged: () => void;
}

/** One ClientPackage with credits, validity and amounts; extend and cancel for the trainer. */
export function ClientPackageCard({ clientPackage: item, onChanged }: ClientPackageCardProps) {
  const { t, i18n } = useTranslation('packages');
  const errorMessage = useErrorMessage();
  const extend = useExtendClientPackage(item.clientId);
  const cancel = useCancelClientPackage(item.clientId);
  const [mode, setMode] = useState<'view' | 'extend' | 'cancel'>('view');
  const [validUntil, setValidUntil] = useState(item.validUntil ?? '');
  const [error, setError] = useState<unknown>();
  const cancelled = item.status === 'Cancelled';
  const outstanding = item.outstandingAmount.amount;
  const headingId = `client-package-${item.id}`;

  const run = async (action: () => Promise<unknown>) => {
    setError(undefined);
    try {
      await action();
      setMode('view');
      onChanged();
    } catch (caught) {
      setError(caught);
    }
  };

  return (
    <article className={styles.card} aria-labelledby={headingId}>
      <h3 id={headingId} className={styles.cardName}>
        {item.name}
      </h3>
      <span className={styles.badges}>
        <Badge tone={statusTone[item.status]}>{t(`clientPackage.status.${item.status}`)}</Badge>
        {item.source === 'OnlinePurchase' && <Badge>{t('clientPackage.online')}</Badge>}
        {outstanding > 0 && <Badge tone="warning">{t('clientPackage.unpaid')}</Badge>}
      </span>
      <dl className={styles.figures}>
        <dt>{t('clientPackage.credits')}</dt>
        <dd>
          {t('clientPackage.creditsValue', {
            remaining: item.remainingCredits,
            total: item.sessionCount,
            minutes: item.sessionDurationMinutes,
          })}
        </dd>
        <dt>{t('clientPackage.validity')}</dt>
        <dd>
          {item.validUntil
            ? t('clientPackage.validFromUntil', {
                from: formatDate(item.validFrom, i18n.language),
                until: formatDate(item.validUntil, i18n.language),
              })
            : t('clientPackage.validFromNoExpiry', {
                from: formatDate(item.validFrom, i18n.language),
              })}
        </dd>
        <dt>{t('clientPackage.price')}</dt>
        <dd>{formatMoney(item.price, i18n.language)}</dd>
        <dt>{t('clientPackage.paid')}</dt>
        <dd>{formatMoney(item.paidAmount, i18n.language)}</dd>
        <dt>{t('clientPackage.outstanding')}</dt>
        <dd>
          {outstanding < 0
            ? t('clientPackage.overpaid', {
                amount: formatMoney(
                  { ...item.outstandingAmount, amount: -outstanding },
                  i18n.language,
                ),
              })
            : formatMoney(item.outstandingAmount, i18n.language)}
        </dd>
      </dl>

      {error !== undefined && <Alert tone="error">{errorMessage(error)}</Alert>}

      {mode === 'extend' ? (
        <Form
          aria-label={t('clientPackage.extendTitle', { name: item.name })}
          onSubmit={(event) => {
            event.preventDefault();
            void run(() => extend.mutateAsync({ id: item.id, validUntil, version: item.version }));
          }}
        >
          <TextField
            label={t('clientPackage.newValidUntil')}
            type="date"
            min={item.validUntil ?? undefined}
            value={validUntil}
            onChange={(event) => {
              setValidUntil(event.target.value);
            }}
          />
          <Button type="submit" disabled={extend.isPending || validUntil === ''}>
            {t('clientPackage.extendSubmit')}
          </Button>
          <Button
            variant="secondary"
            onClick={() => {
              setMode('view');
            }}
          >
            {t('form.cancel')}
          </Button>
        </Form>
      ) : mode === 'cancel' ? (
        <>
          <p>{t('clientPackage.cancelConfirmText')}</p>
          <div className={styles.actions}>
            <Button
              disabled={cancel.isPending}
              onClick={() =>
                void run(() => cancel.mutateAsync({ id: item.id, version: item.version }))
              }
            >
              {t('clientPackage.cancelConfirm')}
            </Button>
            <Button
              variant="secondary"
              onClick={() => {
                setMode('view');
              }}
            >
              {t('clientPackage.keep')}
            </Button>
          </div>
        </>
      ) : (
        !cancelled && (
          <div className={styles.actions}>
            {item.validUntil && (
              <Button
                variant="secondary"
                onClick={() => {
                  setMode('extend');
                }}
              >
                {t('clientPackage.extend')}
              </Button>
            )}
            <Button
              variant="secondary"
              onClick={() => {
                setMode('cancel');
              }}
            >
              {t('clientPackage.cancel')}
            </Button>
          </div>
        )
      )}
    </article>
  );
}
