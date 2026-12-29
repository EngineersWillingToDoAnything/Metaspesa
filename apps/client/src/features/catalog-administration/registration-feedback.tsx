'use client';

import { useState } from 'react';

import type { RegistrationResult } from '@/infrastructure/rest-catalog-administration';

import styles from './catalog-administration.module.css';

type Feedback = {
  kind: 'created' | 'duplicate' | 'error';
  message: string;
  name?: string;
  field?: 'name' | 'logoUrl';
};

export function useRegistrationFeedback() {
  const [pending, setPending] = useState(false);
  const [feedback, setFeedback] = useState<Feedback | null>(null);

  function invalid(
    form: HTMLFormElement,
    field: 'name' | 'logoUrl',
    message: string,
  ) {
    setFeedback({ field, kind: 'error', message });
    form.querySelector<HTMLInputElement>(`input[name="${field}"]`)?.focus();
  }

  async function submit(
    form: HTMLFormElement,
    name: string,
    create: () => Promise<RegistrationResult>,
    successMessage: string,
  ) {
    setPending(true);
    setFeedback(null);
    const result = await create();
    setPending(false);

    switch (result.kind) {
      case 'created':
        form.reset();
        setFeedback({ kind: 'created', message: successMessage, name });
        return true;
      case 'duplicate':
        setFeedback({ kind: 'duplicate', message: 'Already registered', name });
        return false;
      case 'error':
        setFeedback(result);
        return false;
    }
  }

  return { feedback, invalid, pending, submit };
}

export function RegistrationFeedback({
  feedback,
  id,
}: Readonly<{ feedback: Feedback | null; id?: string }>) {
  return (
    <output id={id}>
      {feedback !== null && (
        <span
          className={styles.feedback}
          data-error={feedback.kind === 'error'}
        >
          {feedback.name ? <strong>{feedback.name} · </strong> : null}
          <span>{feedback.message}</span>
        </span>
      )}
    </output>
  );
}
