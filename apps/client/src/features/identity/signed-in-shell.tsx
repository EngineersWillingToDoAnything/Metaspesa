'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { createContext, useContext, useState, type ReactNode } from 'react';
import { createPortal } from 'react-dom';

import FieldNotesBrand from './field-notes-brand';

import styles from './field-notes.module.css';

const links = [
  {
    href: '/shopping',
    label: 'Shopping',
    path: 'M9 5h12M9 12h12M9 19h12M3 5h1M3 12h1M3 19h1',
  },
  {
    href: '/markets',
    label: 'Catalogue',
    path: 'M17 10a7 7 0 1 1-14 0 7 7 0 0 1 14 0M15 15l6 6',
  },
  {
    href: '/evolution',
    label: 'Price evolution',
    path: 'M3 3v18h18M6 15l5-6 4 3 6-8',
  },
];

const RailContentTarget = createContext<HTMLDivElement | null>(null);

export function SignedInRailContent({
  children,
}: Readonly<{ children: ReactNode }>) {
  const target = useContext(RailContentTarget);
  return target ? createPortal(children, target) : null;
}

export default function SignedInShell({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  const pathname = usePathname();
  const [railContentTarget, setRailContentTarget] =
    useState<HTMLDivElement | null>(null);

  return (
    <RailContentTarget.Provider value={railContentTarget}>
      <div className={styles.shell}>
        <header className={styles.rail}>
          <Link className={styles.railBrand} href="/markets">
            <FieldNotesBrand />
          </Link>
          <nav className={styles.navigation} aria-label="Main navigation">
            {links.map(({ href, label, path }) => (
              <Link
                key={href}
                href={href}
                aria-current={pathname === href ? 'page' : undefined}
                aria-label={label}
              >
                <svg
                  aria-hidden="true"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                >
                  <path d={path} />
                </svg>
                <span>{label}</span>
              </Link>
            ))}
          </nav>
          <div ref={setRailContentTarget} className={styles.railContent} />
        </header>
        <main className={styles.main}>{children}</main>
      </div>
    </RailContentTarget.Provider>
  );
}
