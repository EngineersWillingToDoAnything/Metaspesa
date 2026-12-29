'use client';

import { useId, useState, type SubmitEvent } from 'react';

import { registerBrand } from '@/infrastructure/rest-catalog-administration';

import {
  isRegistrationOutcome,
  rowLabels,
  type ImportRow,
} from './catalog-import-rows';
import {
  RegistrationFeedback,
  useRegistrationFeedback,
} from './registration-feedback';
import { RegistrationPanel } from './registration-panel';

import styles from './catalog-administration.module.css';

export function BrandAdministration() {
  const { feedback, invalid, pending, submit } = useRegistrationFeedback();
  const [importRows, setImportRows] = useState<ImportRow[]>([]);
  const formId = useId();
  const invalidName = feedback?.field === 'name';
  const error = feedback?.kind === 'error' ? feedback : null;
  const outcome = error ? null : feedback;
  const imported = importRows.filter(({ status }) =>
    isRegistrationOutcome(status),
  );

  async function register(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;

    const form = event.currentTarget;
    const nameValue = new FormData(form).get('name');
    const name = typeof nameValue === 'string' ? nameValue.trim() : '';
    if (!name) {
      invalid(form, 'name', 'Brand name is required.');
      return;
    }

    await submit(form, name, () => registerBrand({ name }), 'Brand registered');
  }

  return (
    <>
      <RegistrationPanel entity="brand" onResults={setImportRows}>
        <form className={styles.form} noValidate onSubmit={register}>
          <label>
            <span>Brand name</span>
            <input
              aria-describedby={invalidName ? `${formId}-feedback` : undefined}
              aria-invalid={invalidName || undefined}
              name="name"
              placeholder="e.g. Kaiku"
              readOnly={pending}
              required
            />
          </label>
          <button className={styles.primary} type="submit" disabled={pending}>
            {pending ? 'Registering…' : 'Register brand'}
          </button>
        </form>
        <RegistrationFeedback feedback={error} id={`${formId}-feedback`} />
      </RegistrationPanel>
      <section className={styles.sheet} aria-labelledby={`${formId}-results`}>
        <h2 className={styles.formHeading} id={`${formId}-results`}>
          Brand registration results
        </h2>
        <output className="sr-only">
          {outcome ? `${outcome.name} · ${outcome.message}` : ''}
        </output>
        {!outcome && imported.length === 0 && (
          <p>Results from single registrations and imports will appear here.</p>
        )}
        {(outcome !== null || imported.length > 0) && (
          <ul className={styles.records}>
            {outcome !== null && (
              <li>
                <div>
                  <strong>{outcome.name}</strong>
                  <small>{outcome.message}</small>
                </div>
              </li>
            )}
            {imported.map(row => (
              <li key={row.position}>
                <div>
                  <strong>{row.name}</strong>
                  <small>
                    Row {row.position} · {rowLabels[row.status]}
                    {row.confirmedOnRetry === true && ' on retry'}
                  </small>
                </div>
              </li>
            ))}
          </ul>
        )}
      </section>
    </>
  );
}
