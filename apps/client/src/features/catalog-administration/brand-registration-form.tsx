'use client';

import { useId, type SubmitEvent } from 'react';

import { registerBrand } from '@/infrastructure/rest-catalog-administration';

import {
  RegistrationFeedback,
  useRegistrationFeedback,
} from './registration-feedback';

import styles from './catalog-administration.module.css';

export function BrandRegistrationForm() {
  const { feedback, invalid, pending, submit } = useRegistrationFeedback();
  const formId = useId();
  const invalidName = feedback?.field === 'name';
  const error = feedback?.kind === 'error' ? feedback : null;
  const outcome = error ? null : feedback;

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
      <section className={styles.sheet} aria-labelledby={`${formId}-heading`}>
        <h2 className={styles.formHeading} id={`${formId}-heading`}>
          Register brands
        </h2>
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
      </section>
      <section className={styles.sheet} aria-labelledby={`${formId}-results`}>
        <h2 className={styles.formHeading} id={`${formId}-results`}>
          Brand registration results
        </h2>
        {!outcome && <p>Register a brand to see its result.</p>}
        <RegistrationFeedback feedback={outcome} />
      </section>
    </>
  );
}
