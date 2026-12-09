import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import type { PublicSettings } from '@/features/settings';
import { useMyPackages, useShop } from '@/features/shop';
import { useErrorMessage } from '@/shared/i18n/useErrorMessage';
import { todayIn } from '@/shared/lib/format';
import { isIsoDate } from '@/shared/lib/timeZone';
import { routePaths } from '@/shared/routing/routePaths';
import { Alert } from '@/shared/ui/Alert';
import { Button } from '@/shared/ui/Button';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import { ChooseOfferStep } from './ChooseOfferStep';
import { ConfirmStep } from './ConfirmStep';
import { creditOffer, payOffer, singleSessions, usableCredits, type Offer } from './offer';
import { OfferSummary } from './OfferSummary';
import { SlotStep } from './SlotStep';
import styles from './Booking.module.css';

/**
 * Client booking flow: choose a credit or a single session → choose a slot → confirm (or pay).
 * The step lives in the URL (`clientPackageId` | `packageId`, `month`, `day`, `start`), so the back button works.
 */
export function Booking({ settings }: { settings: PublicSettings }) {
  const { t } = useTranslation('booking');
  const { t: tCommon } = useTranslation();
  const errorMessage = useErrorMessage();
  const [searchParams, setSearchParams] = useSearchParams();
  const [booked, setBooked] = useState(false);
  const today = todayIn(settings.timeZone);
  const paymentsEnabled = settings.onlinePaymentsEnabled;
  const packages = useMyPackages();
  const shop = useShop(paymentsEnabled);

  const clientPackageId = searchParams.get('clientPackageId');
  const packageId = searchParams.get('packageId');
  const requestedMonth = searchParams.get('month');
  const month = isIsoDate(requestedMonth) && requestedMonth > today ? requestedMonth : today;
  const requestedDay = searchParams.get('day');
  const day = isIsoDate(requestedDay) && requestedDay >= today ? requestedDay : undefined;
  const requestedStart = searchParams.get('start');
  const start =
    requestedStart !== null && !Number.isNaN(Date.parse(requestedStart))
      ? requestedStart
      : undefined;

  const update = (changes: Partial<Record<'month' | 'day' | 'start', string | undefined>>) => {
    const params = new URLSearchParams(searchParams);
    for (const [key, value] of Object.entries(changes) as [string, string | undefined][]) {
      if (value === undefined) params.delete(key);
      else params.set(key, value);
    }
    setSearchParams(params);
  };

  if (booked) {
    return (
      <>
        <Alert tone="info">{t('booked')}</Alert>
        <div className={styles.actions}>
          <ButtonLink to={routePaths.clientAppointments}>{t('toMyAppointments')}</ButtonLink>
          <ButtonLink
            variant="secondary"
            to={routePaths.clientBook}
            onClick={() => {
              setBooked(false);
            }}
          >
            {t('bookAnother')}
          </ButtonLink>
        </div>
      </>
    );
  }

  const shopPending = paymentsEnabled && shop.isPending;
  if (packages.isPending || shopPending) {
    return <p role="status">{tCommon('loading')}</p>;
  }
  const loadError = packages.isError ? packages.error : paymentsEnabled ? shop.error : null;
  if (loadError || packages.data === undefined) {
    return (
      <>
        <Alert tone="error">{errorMessage(loadError)}</Alert>
        <Button
          variant="secondary"
          onClick={() => {
            void packages.refetch();
            if (paymentsEnabled) void shop.refetch();
          }}
        >
          {tCommon('retry')}
        </Button>
      </>
    );
  }

  const credits = usableCredits(packages.data, today);
  const sessions = paymentsEnabled ? singleSessions(shop.data ?? []) : undefined;
  let offer: Offer | undefined;
  if (clientPackageId !== null) {
    const clientPackage = credits.find((candidate) => candidate.id === clientPackageId);
    offer = clientPackage && creditOffer(clientPackage);
  } else if (packageId !== null) {
    const product = sessions?.find((candidate) => candidate.id === packageId);
    offer = product && payOffer(product);
  }
  const chosen = clientPackageId !== null || packageId !== null;

  if (!chosen) {
    return (
      <>
        <p className={styles.step}>{t('step', { step: 1 })}</p>
        <ChooseOfferStep credits={credits} singleSessions={sessions} />
      </>
    );
  }

  if (offer === undefined) {
    return (
      <>
        <Alert tone="error">{t('offerUnavailable')}</Alert>
        <ButtonLink to={routePaths.clientBook}>{t('changeOffer')}</ButtonLink>
      </>
    );
  }

  return (
    <>
      <p className={styles.step}>{t('step', { step: start === undefined ? 2 : 3 })}</p>
      <div className={styles.chosen}>
        <OfferSummary offer={offer} />
        <ButtonLink variant="secondary" to={routePaths.clientBook}>
          {t('changeOffer')}
        </ButtonLink>
      </div>
      {start === undefined ? (
        <SlotStep
          offer={offer}
          timeZone={settings.timeZone}
          today={today}
          month={month}
          day={day}
          onMonthChange={(shown) => {
            update({ month: shown, day: undefined });
          }}
          onSelectDay={(selected) => {
            update({ day: selected });
          }}
          onSelect={(slot) => {
            update({ start: slot });
          }}
        />
      ) : (
        <ConfirmStep
          offer={offer}
          start={start}
          settings={settings}
          onBooked={() => {
            setBooked(true);
          }}
          onChooseOtherTime={() => {
            update({ start: undefined });
          }}
        />
      )}
    </>
  );
}
