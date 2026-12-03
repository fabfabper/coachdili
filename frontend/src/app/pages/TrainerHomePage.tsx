import { useTranslation } from 'react-i18next';
import { Page } from '@/shared/ui/Page';

export default function TrainerHomePage() {
  const { t } = useTranslation();
  return (
    <Page title={t('trainerHome.title')}>
      <p>{t('trainerHome.intro')}</p>
    </Page>
  );
}
