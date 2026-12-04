import { useState, type SyntheticEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { routePaths, trainerClientPath } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { Page } from '@/shared/ui/Page';
import { SelectField } from '@/shared/ui/SelectField';
import { TextField } from '@/shared/ui/TextField';
import { CLIENTS_PAGE_SIZE, useClients, type ClientStatusFilter } from './api';
import { ClientBadges } from './ClientBadges';
import styles from './Clients.module.css';

const statusFilters = [
  'Active',
  'Archived',
  'All',
] as const satisfies readonly ClientStatusFilter[];

function parseStatus(value: string | null): ClientStatusFilter {
  return statusFilters.find((status) => status === value) ?? 'Active';
}

function parsePage(value: string | null): number {
  const page = Number(value);
  return Number.isInteger(page) && page > 0 ? page : 1;
}

/** Trainer: searchable, filterable and paged client list. Search, filter and page live in the URL. */
export default function ClientsPage() {
  const { t } = useTranslation('clients');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const [searchParams, setSearchParams] = useSearchParams();
  const search = searchParams.get('search') ?? '';
  const status = parseStatus(searchParams.get('status'));
  const page = parsePage(searchParams.get('page'));
  const [searchInput, setSearchInput] = useState(search);
  const clients = useClients({ search, status, page });

  const update = (changes: { search?: string; status?: ClientStatusFilter; page?: number }) => {
    const next = { search, status, page: 1, ...changes };
    const params = new URLSearchParams();
    if (next.search) params.set('search', next.search);
    if (next.status !== 'Active') params.set('status', next.status);
    if (next.page > 1) params.set('page', String(next.page));
    setSearchParams(params);
  };

  const onSearch = (event: SyntheticEvent) => {
    event.preventDefault();
    update({ search: searchInput.trim() });
  };

  const totalPages = clients.data
    ? Math.max(1, Math.ceil(clients.data.totalCount / CLIENTS_PAGE_SIZE))
    : 1;

  return (
    <Page title={t('list.title')}>
      <div className={styles.toolbar}>
        <ButtonLink to={routePaths.trainerClientNew}>{t('list.new')}</ButtonLink>
        <form
          role="search"
          className={styles.search}
          onSubmit={onSearch}
          aria-label={t('list.searchLabel')}
        >
          <TextField
            label={t('list.searchLabel')}
            hint={t('list.searchHelp')}
            type="search"
            enterKeyHint="search"
            value={searchInput}
            onChange={(event) => {
              setSearchInput(event.target.value);
            }}
          />
          <Button type="submit" variant="secondary">
            {t('list.searchButton')}
          </Button>
        </form>
        <SelectField
          label={t('list.statusFilter')}
          value={status}
          options={statusFilters.map((value) => ({
            value,
            label: t(`list.statusFilters.${value}`),
          }))}
          onChange={(event) => {
            update({ status: parseStatus(event.target.value) });
          }}
        />
      </div>

      {clients.isPending ? (
        <p role="status">{tCommon('loading')}</p>
      ) : clients.isError || clients.data === undefined ? (
        <>
          <Alert tone="error">{errorMessage(clients.error)}</Alert>
          <Button variant="secondary" onClick={() => void clients.refetch()}>
            {tCommon('retry')}
          </Button>
        </>
      ) : clients.data.items.length === 0 ? (
        <p>{search ? t('list.noResults') : t('list.empty')}</p>
      ) : (
        <>
          <p role="status">{t('list.count', { count: clients.data.totalCount })}</p>
          <ul className={styles.list} aria-busy={clients.isPlaceholderData}>
            {clients.data.items.map((client) => (
              <li key={client.id}>
                <Link to={trainerClientPath(client.id)} className={styles.card}>
                  <span className={styles.cardName}>
                    {client.lastName}, {client.firstName}
                  </span>
                  <span className={styles.cardMeta}>{client.email}</span>
                  {client.phone && <span className={styles.cardMeta}>{client.phone}</span>}
                  <ClientBadges status={client.status} invitationStatus={client.invitationStatus} />
                </Link>
              </li>
            ))}
          </ul>
          {totalPages > 1 && (
            <nav className={styles.pagination} aria-label={t('list.pagination')}>
              <Button
                variant="secondary"
                disabled={page <= 1}
                onClick={() => {
                  update({ page: page - 1 });
                }}
              >
                {t('list.previous')}
              </Button>
              <span>{t('list.pageOf', { page, total: totalPages })}</span>
              <Button
                variant="secondary"
                disabled={page >= totalPages}
                onClick={() => {
                  update({ page: page + 1 });
                }}
              >
                {t('list.next')}
              </Button>
            </nav>
          )}
        </>
      )}
    </Page>
  );
}
