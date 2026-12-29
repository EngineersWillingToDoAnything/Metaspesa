'use client';

import { useId, useState, type ReactNode } from 'react';

import { CatalogImport } from './catalog-import';
import type { ImportEntity, ImportRow } from './catalog-import-rows';

import styles from './catalog-administration.module.css';

export function RegistrationPanel({
  children,
  entity,
  onAttemptFinished,
  onResults,
}: Readonly<{
  children: ReactNode;
  entity: ImportEntity;
  onAttemptFinished?: () => void;
  onResults?: (rows: ImportRow[]) => void;
}>) {
  const heading = useId();
  const singleId = useId();
  const importId = useId();
  const [importing, setImporting] = useState(false);

  return (
    <section aria-labelledby={heading} className={styles.sheet}>
      <h2 className={styles.formHeading} id={heading}>
        Register {entity}s
      </h2>
      <fieldset
        aria-label="Registration method"
        className={`${styles.segments} ${styles.mode}`}
      >
        <button
          aria-controls={singleId}
          aria-pressed={!importing}
          onClick={() => setImporting(false)}
          type="button"
        >
          One {entity}
        </button>
        <button
          aria-controls={importId}
          aria-pressed={importing}
          onClick={() => setImporting(true)}
          type="button"
        >
          Import JSON
        </button>
      </fieldset>
      <div hidden={importing} id={singleId}>
        {children}
      </div>
      <div hidden={!importing} id={importId}>
        <CatalogImport
          entity={entity}
          onAttemptFinished={onAttemptFinished}
          onResults={onResults}
        />
      </div>
    </section>
  );
}
