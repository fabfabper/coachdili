import { useEffect, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, NavLink } from 'react-router';
import { cn } from '@/shared/lib/cn';
import { Dialog } from './Dialog';
import { DumbbellIcon, EllipsisIcon, type IconComponent } from './icons';

export interface NavItem {
  to: string;
  label: string;
  icon: IconComponent;
  end?: boolean;
  /** Shown in the phone tab bar (at most four); the others are under "More". All are in the desktop sidebar. */
  primary?: boolean;
}

/** Selects the accent of tokens.css §4. */
export type Area = 'trainer' | 'client' | 'public';

interface AppShellProps {
  area: Area;
  appName: string;
  homeHref: string;
  navLabel: string;
  navItems: readonly NavItem[];
  /** Header controls such as the language switcher and logout (in the "More" sheet on phones). */
  actions?: ReactNode;
  children: ReactNode;
}

const navLinkClasses = (active: boolean) =>
  cn(
    'flex min-h-14 flex-col items-center justify-center gap-0.5 rounded-[var(--radius-lg)] px-0.5 text-[0.6875rem] font-medium tracking-tight text-muted-foreground no-underline transition-colors hover:no-underline',
    'lg:min-h-11 lg:flex-row lg:justify-start lg:gap-3 lg:px-3 lg:text-base',
    active
      ? 'bg-primary/14 font-semibold text-primary shadow-[inset_0_1px_0_oklch(1_0_0/0.5)]'
      : 'hover:bg-primary/8 hover:text-foreground',
  );

/**
 * Page frame of all layouts. Phones: glass top bar, floating glass tab bar at the bottom (thumb reach) and a
 * "More" sheet. Desktop (`lg`): top bar with the actions and a glass sidebar with all navigation items.
 */
export function AppShell({
  area,
  appName,
  homeHref,
  navLabel,
  navItems,
  actions,
  children,
}: AppShellProps) {
  const { t } = useTranslation();
  const [moreOpen, setMoreOpen] = useState(false);
  const hasNav = navItems.length > 0;
  const moreItems = navItems.filter((item) => !item.primary);

  // On <html>, so that dialogs (rendered in portals) get the area's accent too.
  useEffect(() => {
    const root = document.documentElement;
    root.dataset.area = area;
    return () => {
      delete root.dataset.area;
    };
  }, [area]);

  return (
    <div className="flex min-h-dvh flex-col">
      <header className="glass sticky top-0 z-40 rounded-b-[var(--radius-xl)] border-t-0 px-[max(1rem,env(safe-area-inset-left))] pt-[max(0.5rem,env(safe-area-inset-top))] pb-2 lg:rounded-none lg:border-x-0 lg:px-6">
        <div className="mx-auto flex max-w-[calc(var(--content-max-width)+17rem)] items-center justify-between gap-3">
          <Link
            to={homeHref}
            className="flex min-h-11 min-w-0 items-center gap-2.5 text-lg font-bold text-foreground no-underline hover:no-underline"
          >
            <span
              aria-hidden="true"
              className="grid size-9 shrink-0 place-items-center rounded-[var(--radius-md)] bg-[linear-gradient(160deg,var(--color-primary),var(--color-primary-strong))] text-primary-foreground shadow-[inset_0_1px_0_oklch(1_0_0/0.35)]"
            >
              <DumbbellIcon className="size-5" />
            </span>
            <span className="truncate">{appName}</span>
          </Link>
          {actions && (
            <div className={cn('items-center gap-2', hasNav ? 'hidden lg:flex' : 'flex')}>
              {actions}
            </div>
          )}
        </div>
      </header>

      <div className="mx-auto flex w-full max-w-[calc(var(--content-max-width)+17rem)] flex-1 lg:gap-6 lg:px-6">
        {hasNav && (
          <nav
            aria-label={navLabel}
            className="glass fixed inset-x-[max(0.75rem,env(safe-area-inset-left))] bottom-[max(0.75rem,env(safe-area-inset-bottom))] z-40 rounded-[var(--radius-2xl)] p-1.5 lg:sticky lg:top-24 lg:bottom-auto lg:mt-6 lg:w-60 lg:shrink-0 lg:self-start lg:rounded-[var(--radius-xl)] lg:p-3"
          >
            <ul className="flex items-stretch gap-0.5 lg:flex-col lg:gap-1">
              {navItems.map(({ to, label, icon: Icon, end, primary }) => (
                <li
                  key={to}
                  className={cn('min-w-0 flex-1 lg:flex-none', !primary && 'hidden lg:block')}
                >
                  <NavLink to={to} end={end} className={({ isActive }) => navLinkClasses(isActive)}>
                    <Icon aria-hidden="true" className="size-5 shrink-0" />
                    <span className="max-w-full truncate">{label}</span>
                  </NavLink>
                </li>
              ))}
              <li className="min-w-0 flex-1 lg:hidden">
                <button
                  type="button"
                  aria-haspopup="dialog"
                  className={cn(navLinkClasses(false), 'w-full cursor-pointer')}
                  onClick={() => {
                    setMoreOpen(true);
                  }}
                >
                  <EllipsisIcon aria-hidden="true" className="size-5 shrink-0" />
                  <span className="max-w-full truncate">{t('nav.more')}</span>
                </button>
              </li>
            </ul>
          </nav>
        )}

        <main
          className={cn(
            'min-w-0 flex-1 px-[max(1rem,env(safe-area-inset-left))] pt-5 sm:px-6 lg:px-0 lg:pt-6 lg:pb-12',
            // Room for the floating tab bar on phones.
            hasNav ? 'pb-[calc(6.5rem+env(safe-area-inset-bottom))]' : 'pb-10',
          )}
        >
          <div className="mx-auto max-w-[var(--content-max-width)]">{children}</div>
        </main>
      </div>

      {moreOpen && (
        <Dialog
          title={t('nav.more')}
          onClose={() => {
            setMoreOpen(false);
          }}
        >
          {moreItems.length > 0 && (
            <ul className="flex flex-col gap-1">
              {moreItems.map(({ to, label, icon: Icon, end }) => (
                <li key={to}>
                  <NavLink
                    to={to}
                    end={end}
                    className={({ isActive }) =>
                      cn(navLinkClasses(isActive), 'flex-row justify-start gap-3 px-3 text-base')
                    }
                    onClick={() => {
                      setMoreOpen(false);
                    }}
                  >
                    <Icon aria-hidden="true" className="size-5 shrink-0" />
                    {label}
                  </NavLink>
                </li>
              ))}
            </ul>
          )}
          {actions && <div className="flex flex-wrap items-center gap-3">{actions}</div>}
        </Dialog>
      )}
    </div>
  );
}
