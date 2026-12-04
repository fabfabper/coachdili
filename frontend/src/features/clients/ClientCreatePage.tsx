import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { usePublicSettings } from '@/features/settings';
import { routePaths, trainerClientPath } from '@/shared/routing/routePaths';
import { Page } from '@/shared/ui/Page';
import { useCreateClient, type CreateClientRequest } from './api';
import { ClientForm } from './ClientForm';
import { createdNotice } from './ClientDetailPage.notices';
import { emptyFormValues } from './clientSchema';

export default function ClientCreatePage() {
  const { t } = useTranslation('clients');
  const { t: tCommon } = useTranslation();
  const navigate = useNavigate();
  const create = useCreateClient();
  const publicSettings = usePublicSettings();

  const save = async (request: CreateClientRequest) => {
    const id = await create.mutateAsync(request);
    await navigate(trainerClientPath(id), { state: createdNotice });
  };

  if (publicSettings.isPending) {
    return (
      <Page title={t('create.title')}>
        <p role="status">{tCommon('loading')}</p>
      </Page>
    );
  }

  return (
    <Page title={t('create.title')}>
      <ClientForm
        defaultValues={emptyFormValues(publicSettings.data?.defaultLanguage)}
        submitLabel={t('create.submit')}
        cancelHref={routePaths.trainerClients}
        onSubmit={save}
      />
    </Page>
  );
}
