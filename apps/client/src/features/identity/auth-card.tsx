import Link from 'next/link';
import type { ReactNode } from 'react';

import { authHref } from './destination';
import FieldNotesBrand from './field-notes-brand';

import styles from './field-notes.module.css';

export default function AuthCard({
  children,
  footer,
  heading,
  introduction,
  next,
}: Readonly<{
  children: ReactNode;
  footer: ReactNode;
  heading: string;
  introduction: string;
  next?: string;
}>) {
  return (
    <main className={styles.authScreen} lang="en">
      <div className={styles.authWrap}>
        <Link className={styles.authBrand} href={authHref('/auth/login', next)}>
          <FieldNotesBrand />
        </Link>
        <section className={styles.authCard} aria-labelledby="auth-heading">
          <p className={styles.authIntroduction}>{introduction}</p>
          <h1 id="auth-heading">{heading}</h1>
          {children}
          <p className={styles.authLink}>{footer}</p>
        </section>
      </div>
    </main>
  );
}
