import { useTranslation } from 'react-i18next';
import { useNavigate, useParams } from 'react-router';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { trainerClientPath } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Page } from '@/shared/ui/Page';
import { useClient, useUpdateClient, type UpdateClientRequest } from './api';
import { ClientForm } from './ClientForm';
import { savedNotice } from './ClientDetailPage.notices';
import { toFormValues } from './clientSchema';

export default function ClientEditPage() {
  const { clientId = '' } = useParams();
  const { t } = useTranslation('clients');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const navigate = useNavigate();
  const client = useClient(clientId);
  const update = useUpdateClient(clientId);

  const save = async (request: UpdateClientRequest) => {
    await update.mutateAsync(request);
    await navigate(trainerClientPath(clientId), { state: savedNotice });
  };

  if (client.isPending) {
    return (
      <Page title={t('edit.title')}>
        <p role="status">{tCommon('loading')}</p>
      </Page>
    );
  }

  if (client.isError || client.data === undefined) {
    return (
      <Page title={t('edit.title')}>
        <Alert tone="error">{errorMessage(client.error)}</Alert>
      </Page>
    );
  }

  return (
    <Page title={t('edit.title')}>
      <ClientForm
        defaultValues={toFormValues(client.data)}
        submitLabel={t('edit.submit')}
        cancelHref={trainerClientPath(clientId)}
        onSubmit={save}
      />
    </Page>
  );
}
