import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useLocation, useParams } from 'react-router';
import { ClientPackagesSection } from '@/features/packages';
import { ClientPaymentsSection } from '@/features/payments';
import { usePublicSettings } from '@/features/settings';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { formatDate, formatDateTime, formatMoney } from '@/shared/lib/format';
import { telHref } from '@/shared/lib/phone';
import { routePaths, trainerClientEditPath } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import {
  useArchiveClient,
  useClient,
  useInviteClient,
  useReactivateClient,
  clientKeys,
  type ClientDetails,
} from './api';
import { ClientBadges } from './ClientBadges';
import { initialNotice, type Notice } from './ClientDetailPage.notices';
import styles from './Clients.module.css';

export default function ClientDetailPage() {
  const { clientId = '' } = useParams();
  const { t } = useTranslation('clients');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const client = useClient(clientId);

  if (client.isPending) {
    return (
      <Page title={t('detail.title')}>
        <p role="status">{tCommon('loading')}</p>
      </Page>
    );
  }

  if (client.isError || client.data === undefined) {
    return (
      <Page title={t('detail.title')}>
        <Alert tone="error">{errorMessage(client.error)}</Alert>
        <ButtonLink to={routePaths.trainerClients} variant="secondary">
          {t('detail.backToList')}
        </ButtonLink>
      </Page>
    );
  }

  return <ClientDetail client={client.data} />;
}

function ClientDetail({ client }: { client: ClientDetails }) {
  const { t, i18n } = useTranslation('clients');
  const errorMessage = useErrorMessage();
  const location = useLocation();
  const { data: publicSettings } = usePublicSettings();
  const [notice, setNotice] = useState<Notice | undefined>(() => initialNotice(location.state));
  const [actionError, setActionError] = useState<unknown>();
  const [confirmArchive, setConfirmArchive] = useState(false);
  const invite = useInviteClient(client.id);
  const archive = useArchiveClient(client.id);
  const reactivate = useReactivateClient(client.id);
  const busy = invite.isPending || archive.isPending || reactivate.isPending;
  const archived = client.status === 'Archived';
  const queryClient = useQueryClient();
  const outstanding = client.outstandingAmount.amount;
  // Sales and payments change the client's outstanding amount.
  const refreshClient = () => {
    void queryClient.invalidateQueries({ queryKey: clientKeys.detail(client.id) });
  };

  const run = async (action: () => Promise<unknown>, done: Notice) => {
    setNotice(undefined);
    setActionError(undefined);
    try {
      await action();
      setNotice(done);
    } catch (error) {
      setActionError(error);
    }
  };

  return (
    <Page title={`${client.firstName} ${client.lastName}`}>
      <div className={styles.summary}>
        <ClientBadges status={client.status} invitationStatus={client.invitationStatus} />
        {outstanding !== 0 && (
          <p>
            {outstanding > 0
              ? t('detail.outstanding', {
                  amount: formatMoney(client.outstandingAmount, i18n.language),
                })
              : t('detail.overpaid', {
                  amount: formatMoney(
                    { ...client.outstandingAmount, amount: -outstanding },
                    i18n.language,
                  ),
                })}
          </p>
        )}
        {notice && (
          <Alert tone="info">{t(`detail.notices.${notice}`, { email: client.email })}</Alert>
        )}
        {actionError !== undefined && <Alert tone="error">{errorMessage(actionError)}</Alert>}
      </div>

      <section className={styles.section} aria-labelledby="client-contact">
        <h2 id="client-contact">{t('detail.contact')}</h2>
        <dl className={styles.details}>
          <dt>{t('fields.email')}</dt>
          <dd>
            <a href={`mailto:${client.email}`}>{client.email}</a>
          </dd>
          <dt>{t('fields.phone')}</dt>
          <dd>
            {client.phone ? <a href={telHref(client.phone)}>{client.phone}</a> : t('detail.none')}
          </dd>
          <dt>{t('fields.dateOfBirth')}</dt>
          <dd>
            {client.dateOfBirth ? formatDate(client.dateOfBirth, i18n.language) : t('detail.none')}
          </dd>
          <dt>{t('fields.preferredLanguage')}</dt>
          <dd>{t(`languages.${client.preferredLanguage === 'en' ? 'en' : 'de'}`)}</dd>
        </dl>
        <div className={styles.actions}>
          <ButtonLink to={trainerClientEditPath(client.id)} variant="secondary">
            {t('detail.edit')}
          </ButtonLink>
        </div>
      </section>

      <ClientPackagesSection clientId={client.id} canSell={!archived} onChanged={refreshClient} />

      <ClientPaymentsSection clientId={client.id} onChanged={refreshClient} />

      <section className={styles.section} aria-labelledby="client-notes">
        <h2 id="client-notes">{t('fields.trainerNotes')}</h2>
        <p className={styles.notes}>{client.trainerNotes ?? t('detail.noNotes')}</p>
      </section>

      <section className={styles.section} aria-labelledby="client-login">
        <h2 id="client-login">{t('detail.login')}</h2>
        <p>
          {t(`detail.invitationText.${client.invitationStatus}`, {
            date:
              client.invitedAt && publicSettings
                ? formatDateTime(client.invitedAt, i18n.language, publicSettings.timeZone)
                : '',
          })}
        </p>
        {client.invitationStatus !== 'Accepted' && !archived && (
          <div className={styles.actions}>
            <Button disabled={busy} onClick={() => void run(() => invite.mutateAsync(), 'invited')}>
              {client.invitationStatus === 'Pending'
                ? t('detail.resendInvitation')
                : t('detail.invite')}
            </Button>
          </div>
        )}
      </section>

      <section className={styles.section} aria-labelledby="client-status">
        <h2 id="client-status">{t('detail.statusTitle')}</h2>
        {archived ? (
          <>
            <p>{t('detail.archivedText')}</p>
            <div className={styles.actions}>
              <Button
                variant="secondary"
                disabled={busy}
                onClick={() => void run(() => reactivate.mutateAsync(), 'reactivated')}
              >
                {t('detail.reactivate')}
              </Button>
            </div>
          </>
        ) : confirmArchive ? (
          <>
            <p>{t('detail.archiveConfirmText')}</p>
            <div className={styles.actions}>
              <Button
                disabled={busy}
                onClick={() =>
                  void run(async () => {
                    await archive.mutateAsync();
                    setConfirmArchive(false);
                  }, 'archived')
                }
              >
                {t('detail.archiveConfirm')}
              </Button>
              <Button
                variant="secondary"
                disabled={busy}
                onClick={() => {
                  setConfirmArchive(false);
                }}
              >
                {t('detail.archiveCancel')}
              </Button>
            </div>
          </>
        ) : (
          <>
            <p>{t('detail.activeText')}</p>
            <div className={styles.actions}>
              <Button
                variant="secondary"
                disabled={busy}
                onClick={() => {
                  setNotice(undefined);
                  setConfirmArchive(true);
                }}
              >
                {t('detail.archive')}
              </Button>
            </div>
          </>
        )}
      </section>

      <div className={styles.section}>
        <ButtonLink to={routePaths.trainerClients} variant="secondary">
          {t('detail.backToList')}
        </ButtonLink>
      </div>
    </Page>
  );
}
