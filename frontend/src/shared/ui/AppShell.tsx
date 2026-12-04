import type { ReactNode } from 'react';
import { Link, NavLink } from 'react-router';
import styles from './AppShell.module.css';

export interface NavItem {
  to: string;
  label: string;
  end?: boolean;
}

interface AppShellProps {
  appName: string;
  homeHref: string;
  navLabel: string;
  navItems: readonly NavItem[];
  /** Header controls such as the language switcher and logout. */
  actions?: ReactNode;
  children: ReactNode;
}

/** Page frame shared by all layouts: header with app name and navigation, main content area. */
export function AppShell({
  appName,
  homeHref,
  navLabel,
  navItems,
  actions,
  children,
}: AppShellProps) {
  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <div className={styles.topRow}>
          <Link to={homeHref} className={styles.brand}>
            {appName}
          </Link>
          {actions && <div className={styles.actions}>{actions}</div>}
        </div>
        {navItems.length > 0 && (
          <nav aria-label={navLabel}>
            <ul className={styles.navList}>
              {navItems.map((item) => (
                <li key={item.to}>
                  <NavLink to={item.to} end={item.end}>
                    {item.label}
                  </NavLink>
                </li>
              ))}
            </ul>
          </nav>
        )}
      </header>
      <main className={styles.main}>{children}</main>
    </div>
  );
}
