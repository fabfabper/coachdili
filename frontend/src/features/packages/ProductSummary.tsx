import { useTranslation } from 'react-i18next';
import { formatMoney } from '@/shared/lib/format';

interface ProductSummaryProps {
  sessionCount: number;
  sessionDurationMinutes: number;
  price: { amount: number; currency: string };
  validityDays?: number | null;
}

/** One line such as "10 × 60 min · CHF 1’000.00 · valid 180 days". */
export function ProductSummary({
  sessionCount,
  sessionDurationMinutes,
  price,
  validityDays,
}: ProductSummaryProps) {
  const { t, i18n } = useTranslation('packages');
  const parts = [
    t('summary.sessions', { count: sessionCount, minutes: sessionDurationMinutes }),
    formatMoney(price, i18n.language),
  ];
  if (validityDays !== undefined) {
    parts.push(
      validityDays === null
        ? t('summary.noExpiry')
        : t('summary.validity', { count: validityDays }),
    );
  }
  return <>{parts.join(' · ')}</>;
}
