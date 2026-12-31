'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { createContext, useContext, useState, type ReactNode } from 'react';
import { createPortal } from 'react-dom';

import type { ShopperProfile, ShopperRole } from '@/lib/auth-contracts';

import FieldNotesBrand from './field-notes-brand';
import ShopperAccountTools from './shopper-account-tools';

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
];
const administrationLink = {
  href: '/administration',
  label: 'Administration',
  path: 'M12 2 3.8 5v6.2C3.8 16 8 20 12 22c4-2 8.2-6 8.2-10.8V5Z M8.5 11.6l2.4 2.4 4.9-5',
};

const RailContentTarget = createContext<HTMLDivElement | null>(null);

export function SignedInRailContent({
  children,
}: Readonly<{ children: ReactNode }>) {
  const target = useContext(RailContentTarget);
  return target ? createPortal(children, target) : null;
}

export default function SignedInShell({
  children,
  profile,
  role,
}: Readonly<{
  children: React.ReactNode;
  profile?: ShopperProfile;
  role?: ShopperRole;
}>) {
  const pathname = usePathname();
  const [railContentTarget, setRailContentTarget] =
    useState<HTMLDivElement | null>(null);
  const canAdminister = role === 'CatalogAdmin';
  const navigation = canAdminister ? [...links, administrationLink] : links;

  return (
    <RailContentTarget.Provider value={railContentTarget}>
      <div className={styles.shell}>
        <header className={styles.rail}>
          <Link className={styles.railBrand} href="/markets">
            <FieldNotesBrand />
          </Link>
          <nav className={styles.navigation} aria-label="Main navigation">
            {navigation.map(({ href, label, path }) => (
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
          <ShopperAccountTools key={profile?.id} profile={profile} />
        </header>
        <main className={styles.main}>{children}</main>
      </div>
    </RailContentTarget.Provider>
  );
}
