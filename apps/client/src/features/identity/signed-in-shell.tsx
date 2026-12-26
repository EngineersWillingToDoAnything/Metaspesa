'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';

import styles from './field-notes.module.css';

const links = [
  { href: '/markets', icon: 'storefront', label: 'Catalogue' },
  { href: '/shopping', icon: 'list_alt', label: 'Shopping' },
  { href: '/evolution', icon: 'monitoring', label: 'Evolution' },
];

export default function SignedInShell({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  const pathname = usePathname();

  return (
    <div className={styles.shell}>
      <header className={styles.rail}>
        <Link className={styles.brand} href="/markets">
          Metaspesa
        </Link>
        <nav className={styles.navigation} aria-label="Main navigation">
          {links.map(({ href, label, icon }) => (
            <Link
              key={href}
              href={href}
              aria-current={pathname === href ? 'page' : undefined}
            >
              <span className="material-symbols-outlined" aria-hidden="true">
                {icon}
              </span>
              {label}
            </Link>
          ))}
        </nav>
      </header>
      <main className={styles.main}>{children}</main>
    </div>
  );
}
