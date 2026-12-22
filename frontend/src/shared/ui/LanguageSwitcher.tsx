import { useTranslation } from 'react-i18next';
import { cn } from '@/shared/lib/cn';
import { SUPPORTED_LANGUAGES } from '@/shared/i18n/i18n';

/**
 * Switches the UI language with small "DE | EN" toggle buttons (codes instead of flags: a language is not a country).
 * The choice is remembered in localStorage by the i18n language detector.
 */
export function LanguageSwitcher() {
  const { t, i18n } = useTranslation();
  const current = i18n.resolvedLanguage ?? 'de';

  return (
    <div role="group" aria-label={t('language.label')} className="flex items-center">
      {SUPPORTED_LANGUAGES.map((language) => {
        const active = language === current;
        return (
          <button
            key={language}
            type="button"
            lang={language}
            aria-label={t(`language.names.${language}`)}
            aria-pressed={active}
            className={cn(
              // Small visual chip inside a full-size (44px) tap target.
              'group grid size-11 cursor-pointer place-items-center outline-none',
              'focus-visible:[&>span]:ring-[3px] focus-visible:[&>span]:ring-ring/50',
            )}
            onClick={() => {
              if (!active) {
                void i18n.changeLanguage(language);
              }
            }}
          >
            <span
              aria-hidden="true"
              className={cn(
                'grid h-6 min-w-8 place-items-center rounded-[var(--radius-sm)] border px-1 font-[family-name:var(--font-display)] text-xs font-semibold tracking-[var(--letter-spacing-caps)] uppercase transition-colors',
                active
                  ? 'border-primary bg-primary text-primary-foreground'
                  : 'border-[var(--color-border)] text-muted-foreground group-hover:border-primary group-hover:text-primary',
              )}
            >
              {language}
            </span>
          </button>
        );
      })}
    </div>
  );
}
