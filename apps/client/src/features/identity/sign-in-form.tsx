'use client';

import Link from 'next/link';
import { useActionState, useEffect } from 'react';

import AuthCard from './auth-card';
import CredentialField from './credential-field';
import { authHref, resumeDestination } from './destination';
import { login } from './submit-credentials';

import styles from './field-notes.module.css';

export default function SignInForm({ next }: Readonly<{ next?: string }>) {
  const [state, submit, pending] = useActionState(login, null);
  const success = state?.success === true;

  useEffect(() => {
    if (success) window.location.replace(resumeDestination(next));
  }, [next, success]);

  return (
    <AuthCard
      heading="Welcome back"
      introduction="Your notebook"
      next={next}
      footer={
        <>
          New here?{' '}
          <Link href={authHref('/auth/register', next)}>Create account</Link>
        </>
      }
    >
      <form action={submit}>
        <CredentialField
          autoComplete="username"
          label="Username"
          name="username"
          placeholder="Username"
        />
        <CredentialField
          autoComplete="current-password"
          label="Password"
          name="password"
          placeholder="Password"
          type="password"
        />
        {state?.error ? (
          <p className={styles.error} role="alert">
            {state.error}
          </p>
        ) : null}
        <button type="submit" disabled={pending || success}>
          <span>{pending || success ? 'Signing in…' : 'Sign in'}</span>
          <svg
            aria-hidden="true"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
          >
            <path d="M4 12h16m-6-6 6 6-6 6" />
          </svg>
        </button>
      </form>
    </AuthCard>
  );
}
