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
        />
        <CredentialField
          autoComplete="current-password"
          label="Password"
          name="password"
          type="password"
        />
        {state?.error && (
          <p className={styles.error} role="alert">
            {state.error}
          </p>
        )}
        <button type="submit" disabled={pending || success}>
          {pending || success ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
    </AuthCard>
  );
}
