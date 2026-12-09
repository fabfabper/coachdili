import { Link } from 'react-router';
import { useTranslation } from 'react-i18next';
import type { MyPackage, ShopItem } from '@/features/shop';
import { routePaths } from '@/shared/routing/routePaths';
import { creditOffer, offerSearch, payOffer } from './offer';
import { OfferSummary } from './OfferSummary';
import styles from './Booking.module.css';

interface ChooseOfferStepProps {
  credits: MyPackage[];
  /** Undefined while online payments are disabled. */
  singleSessions: ShopItem[] | undefined;
}

/** Step 1: book with one of the client's credits, or book & pay a single session. */
export function ChooseOfferStep({ credits, singleSessions }: ChooseOfferStepProps) {
  const { t } = useTranslation('booking');

  return (
    <>
      <section className={styles.section} aria-labelledby="book-with-credit">
        <h2 id="book-with-credit">{t('choose.withCredit')}</h2>
        {credits.length === 0 ? (
          <p>{t('choose.noCredits')}</p>
        ) : (
          <ul className={styles.list}>
            {credits.map((clientPackage) => {
              const offer = creditOffer(clientPackage);
              return (
                <li key={clientPackage.id}>
                  <Link
                    className={styles.option}
                    to={{ pathname: routePaths.clientBook, search: offerSearch(offer.choice) }}
                  >
                    <OfferSummary offer={offer} />
                  </Link>
                </li>
              );
            })}
          </ul>
        )}
      </section>

      {singleSessions !== undefined && (
        <section className={styles.section} aria-labelledby="book-and-pay">
          <h2 id="book-and-pay">{t('choose.payOnline')}</h2>
          {singleSessions.length === 0 ? (
            <p>{t('choose.noSingleSessions')}</p>
          ) : (
            <>
              <p className={styles.meta}>{t('choose.payOnlineHint')}</p>
              <ul className={styles.list}>
                {singleSessions.map((product) => {
                  const offer = payOffer(product);
                  return (
                    <li key={product.id}>
                      <Link
                        className={styles.option}
                        to={{ pathname: routePaths.clientBook, search: offerSearch(offer.choice) }}
                      >
                        <OfferSummary offer={offer} />
                      </Link>
                    </li>
                  );
                })}
              </ul>
            </>
          )}
          <Link to={routePaths.clientShop}>{t('choose.toShop')}</Link>
        </section>
      )}
    </>
  );
}
