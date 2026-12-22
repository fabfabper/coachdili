import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { usePublicSettings } from '@/features/settings';
import { routePaths } from '@/shared/routing/routePaths';
import { Badge } from '@/shared/ui/Badge';
import { ButtonLink } from '@/shared/ui/ButtonLink';
import coverImage from './assets/coming-soon.jpg';
import styles from './HomePage.module.css';

/** Public landing page: "coming soon" teaser with a studio photo; existing users can still sign in. */
export default function HomePage() {
  const { t } = useTranslation();
  const headingId = useId();
  const { data: publicSettings } = usePublicSettings();

  return (
    <section aria-labelledby={headingId} className={styles.hero}>
      <figure className={styles.figure}>
        <img
          src={coverImage}
          alt={t('home.imageAlt')}
          width={768}
          height={1152}
          fetchPriority="high"
          className={styles.image}
        />
        {/* Decorative signature over the photo; the name is already in the header for screen readers. */}
        <span aria-hidden="true" className={styles.signature}>
          {publicSettings?.practiceName ?? t('appName')}
        </span>
      </figure>
      <div className={styles.card}>
        <Badge>{t('home.badge')}</Badge>
        <h1 id={headingId} className={styles.title}>
          {t('home.title')}
        </h1>
        <p className={styles.intro}>{t('home.intro')}</p>
        <p className={styles.hint}>{t('home.loginHint')}</p>
        <ButtonLink to={routePaths.login} variant="secondary">
          {t('home.login')}
        </ButtonLink>
      </div>
    </section>
  );
}
