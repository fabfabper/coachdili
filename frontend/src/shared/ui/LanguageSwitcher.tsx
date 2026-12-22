import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { SUPPORTED_LANGUAGES, type Language } from '@/shared/i18n/i18n';
import { NativeSelect, NativeSelectOption } from './shadcn/native-select';

function isLanguage(value: string): value is Language {
  return (SUPPORTED_LANGUAGES as readonly string[]).includes(value);
}

/** Switches the UI language; the choice is remembered in localStorage by the i18n language detector. */
export function LanguageSwitcher() {
  const { t, i18n } = useTranslation();
  const id = useId();
  const current = i18n.resolvedLanguage ?? 'de';

  return (
    <div className="w-36">
      {/* Visually hidden but announced: the select shows the language names itself. */}
      <label htmlFor={id} className="sr-only">
        {t('language.label')}
      </label>
      <NativeSelect
        id={id}
        className="rounded-[var(--radius-sm)]"
        value={current}
        onChange={(event) => {
          if (isLanguage(event.target.value)) {
            void i18n.changeLanguage(event.target.value);
          }
        }}
      >
        {SUPPORTED_LANGUAGES.map((language) => (
          <NativeSelectOption key={language} value={language}>
            {t(`language.names.${language}`)}
          </NativeSelectOption>
        ))}
      </NativeSelect>
    </div>
  );
}
