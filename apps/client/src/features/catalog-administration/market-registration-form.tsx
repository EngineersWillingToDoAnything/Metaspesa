'use client';

import { useId, type SubmitEvent } from 'react';

import { registerMarket } from '@/infrastructure/rest-catalog-administration';

import {
  RegistrationFeedback,
  useRegistrationFeedback,
} from './registration-feedback';

import styles from './catalog-administration.module.css';

export function MarketRegistrationForm({
  onRegistered,
}: Readonly<{ onRegistered: () => void }>) {
  const { feedback, invalid, pending, submit } = useRegistrationFeedback();
  const formId = useId();
  const invalidName = feedback?.field === 'name';
  const invalidLogo = feedback?.field === 'logoUrl';

  async function register(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;

    const form = event.currentTarget;
    const values = new FormData(form);
    const nameValue = values.get('name');
    const logoUrlValue = values.get('logoUrl');
    const name = typeof nameValue === 'string' ? nameValue.trim() : '';
    const logoUrl = typeof logoUrlValue === 'string' ? logoUrlValue.trim() : '';
    if (!name) {
      invalid(form, 'name', 'Market name is required.');
      return;
    }
    if (logoUrl && !URL.canParse(logoUrl)) {
      invalid(form, 'logoUrl', 'Enter an absolute logo URL.');
      return;
    }

    const created = await submit(
      form,
      name,
      () => registerMarket({ logoUrl: logoUrl || undefined, name }),
      'Market registered',
    );
    if (created) onRegistered();
  }

  return (
    <section className={styles.sheet} aria-labelledby={`${formId}-heading`}>
      <h2 className={styles.formHeading} id={`${formId}-heading`}>
        Register markets
      </h2>
      <form className={styles.form} noValidate onSubmit={register}>
        <label>
          <span>Market name</span>
          <input
            aria-describedby={invalidName ? `${formId}-feedback` : undefined}
            aria-invalid={invalidName || undefined}
            name="name"
            placeholder="e.g. Alcampo"
            readOnly={pending}
            required
          />
        </label>
        <label>
          <span>Logo URL</span>
          <small>Optional</small>
          <input
            aria-describedby={invalidLogo ? `${formId}-feedback` : undefined}
            aria-invalid={invalidLogo || undefined}
            name="logoUrl"
            placeholder="https://…"
            readOnly={pending}
            type="url"
          />
        </label>
        <button className={styles.primary} type="submit" disabled={pending}>
          {pending ? 'Registering…' : 'Register market'}
        </button>
      </form>
      <RegistrationFeedback feedback={feedback} id={`${formId}-feedback`} />
    </section>
  );
}
