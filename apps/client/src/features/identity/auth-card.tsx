import type { ReactNode } from 'react';

import styles from './field-notes.module.css';

export default function AuthCard({
  children,
  footer,
  heading,
}: Readonly<{ children: ReactNode; footer: ReactNode; heading: string }>) {
  return (
    <main className={styles.authScreen} lang="en">
      <div className={styles.authWrap}>
        <div className={styles.brand}>Metaspesa</div>
        <section className={styles.authCard} aria-labelledby="auth-heading">
          <h1 id="auth-heading">{heading}</h1>
          {children}
          <p className={styles.authLink}>{footer}</p>
        </section>
      </div>
    </main>
  );
}
