import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { useClientPackages } from './api';
import { ClientPackageCard } from './ClientPackageCard';
import { SellPackageForm } from './SellPackageForm';
import styles from './Packages.module.css';

interface ClientPackagesSectionProps {
  clientId: string;
  /** Archived clients cannot buy (the API rejects the sale anyway). */
  canSell: boolean;
  /** Called after a sale, extension or cancellation (e.g. to refresh the client's outstanding amount). */
  onChanged: () => void;
}

/** Client detail: the client's packages and single sessions, and selling a new one. */
export function ClientPackagesSection({
  clientId,
  canSell,
  onChanged,
}: ClientPackagesSectionProps) {
  const { t } = useTranslation('packages');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const clientPackages = useClientPackages(clientId);
  const [selling, setSelling] = useState(false);
  const [sold, setSold] = useState(false);

  return (
    <section className={styles.section} aria-labelledby="client-packages">
      <h2 id="client-packages">{t('clientPackage.title')}</h2>
      {sold && <Alert tone="info">{t('sell.done')}</Alert>}
      {selling ? (
        <SellPackageForm
          clientId={clientId}
          onSold={() => {
            setSelling(false);
            setSold(true);
            onChanged();
          }}
          onCancel={() => {
            setSelling(false);
          }}
        />
      ) : (
        canSell && (
          <div className={styles.actions}>
            <Button
              onClick={() => {
                setSold(false);
                setSelling(true);
              }}
            >
              {t('sell.open')}
            </Button>
          </div>
        )
      )}

      {clientPackages.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : clientPackages.isError || clientPackages.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(clientPackages.error)}</Alert>
          <Button variant="secondary" onClick={() => void clientPackages.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : clientPackages.data.length === 0 ? (
        <p>{t('clientPackage.empty')}</p>
      ) : (
        <ul className={styles.list}>
          {clientPackages.data.map((item) => (
            <li key={item.id}>
              <ClientPackageCard clientPackage={item} onChanged={onChanged} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
