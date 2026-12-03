import { useTranslation } from 'react-i18next';

/** Rendered while the first lazy route module of a page load is fetched. */
export function InitialLoadingFallback() {
  const { t } = useTranslation();
  return <p role="status">{t('loading')}</p>;
}
