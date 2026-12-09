import { createInstance } from 'i18next';
import LanguageDetector from 'i18next-browser-languagedetector';
import { initReactI18next } from 'react-i18next';
import deAppointments from './locales/de/appointments.json';
import deAuth from './locales/de/auth.json';
import deBooking from './locales/de/booking.json';
import deClients from './locales/de/clients.json';
import deCommon from './locales/de/common.json';
import deErrors from './locales/de/errors.json';
import dePackages from './locales/de/packages.json';
import dePayments from './locales/de/payments.json';
import deSettings from './locales/de/settings.json';
import deShop from './locales/de/shop.json';
import enAppointments from './locales/en/appointments.json';
import enAuth from './locales/en/auth.json';
import enBooking from './locales/en/booking.json';
import enClients from './locales/en/clients.json';
import enCommon from './locales/en/common.json';
import enErrors from './locales/en/errors.json';
import enPackages from './locales/en/packages.json';
import enPayments from './locales/en/payments.json';
import enSettings from './locales/en/settings.json';
import enShop from './locales/en/shop.json';

export const SUPPORTED_LANGUAGES = ['de', 'en'] as const;
export type Language = (typeof SUPPORTED_LANGUAGES)[number];
export const DEFAULT_LANGUAGE: Language = 'de';

export const resources = {
  de: {
    common: deCommon,
    errors: deErrors,
    auth: deAuth,
    clients: deClients,
    settings: deSettings,
    packages: dePackages,
    payments: dePayments,
    shop: deShop,
    appointments: deAppointments,
    booking: deBooking,
  },
  en: {
    common: enCommon,
    errors: enErrors,
    auth: enAuth,
    clients: enClients,
    settings: enSettings,
    packages: enPackages,
    payments: enPayments,
    shop: enShop,
    appointments: enAppointments,
    booking: enBooking,
  },
} as const;

export const i18n = createInstance();

// Resolution order (docs/frontend.md §5): ?lang= → localStorage → browser → de.
// The user's preference from /api/auth/me is applied by the auth feature once it is available.
void i18n
  .use(LanguageDetector)
  .use(initReactI18next)
  .init({
    resources,
    supportedLngs: SUPPORTED_LANGUAGES,
    nonExplicitSupportedLngs: true,
    load: 'languageOnly',
    fallbackLng: DEFAULT_LANGUAGE,
    ns: [
      'common',
      'errors',
      'auth',
      'clients',
      'settings',
      'packages',
      'payments',
      'shop',
      'appointments',
      'booking',
    ],
    defaultNS: 'common',
    initAsync: false,
    interpolation: { escapeValue: false },
    detection: {
      order: ['querystring', 'localStorage', 'navigator'],
      lookupQuerystring: 'lang',
      lookupLocalStorage: 'coachdili.language',
      caches: ['localStorage'],
    },
  });

function syncDocumentLanguage(language: string) {
  document.documentElement.lang = language;
}

syncDocumentLanguage(i18n.resolvedLanguage ?? DEFAULT_LANGUAGE);
i18n.on('languageChanged', syncDocumentLanguage);
