import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { Page } from '@/shared/ui/Page';
import { usePracticeSettings } from './api';
import { SettingsForm, type SaveOutcome } from './SettingsForm';

export default function SettingsPage() {
  const { t } = useTranslation('settings');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const settings = usePracticeSettings();
  const [outcome, setOutcome] = useState<SaveOutcome>();

  if (settings.isPending) {
    return (
      <Page title={t('title')}>
        <p role="status">{tCommon('loading')}</p>
      </Page>
    );
  }

  if (settings.isError || settings.data === undefined) {
    return (
      <Page title={t('title')}>
        <Alert tone="error">{errorMessage(settings.error)}</Alert>
        <Button variant="secondary" onClick={() => void settings.refetch()}>
          {tCommon('retry')}
        </Button>
      </Page>
    );
  }

  return (
    <Page title={t('title')}>
      <p>{t('intro')}</p>
      {/* A new version (after saving or reloading) starts the form from the stored values. */}
      <SettingsForm key={settings.data.version} settings={settings.data} onOutcome={setOutcome} />
      {outcome?.kind === 'saved' && <Alert tone="info">{t('saved')}</Alert>}
      {outcome?.kind === 'error' && <Alert tone="error">{errorMessage(outcome.error)}</Alert>}
      {outcome?.kind === 'conflict' && (
        <>
          <Alert tone="error">{t('conflict')}</Alert>
          <Button
            variant="secondary"
            onClick={() => {
              setOutcome(undefined);
              void settings.refetch();
            }}
          >
            {t('reload')}
          </Button>
        </>
      )}
    </Page>
  );
}
