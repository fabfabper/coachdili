import { useTranslation } from 'react-i18next';
import { Badge } from '@/shared/ui/Badge';
import type { Product } from './api';
import styles from './Packages.module.css';

/** Kind, active state and where the product can be bought. */
export function ProductBadges({ product }: { product: Product }) {
  const { t } = useTranslation('packages');
  return (
    <span className={styles.badges}>
      <Badge>{t(`kind.${product.kind}`)}</Badge>
      {!product.isActive && <Badge tone="muted">{t('status.Inactive')}</Badge>}
      <Badge tone={product.isAvailableOnline ? 'success' : 'neutral'}>
        {product.isAvailableOnline ? t('availability.online') : t('availability.trainerOnly')}
      </Badge>
    </span>
  );
}
