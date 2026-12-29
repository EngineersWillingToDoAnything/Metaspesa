'use client';

import Link from 'next/link';
import { useActionState, useEffect } from 'react';

import AuthCard from './auth-card';
import CredentialField from './credential-field';
import { authHref } from './destination';
import { register } from './submit-credentials';

import styles from './field-notes.module.css';

export default function RegistrationForm({
  next,
}: Readonly<{ next?: string }>) {
  const [state, submit, pending] = useActionState(register, null);
  const success = state?.success === true;
  const signInHref = authHref('/auth/login', next);

  useEffect(() => {
    if (success) window.location.replace(signInHref);
  }, [signInHref, success]);

  return (
    <AuthCard
      heading="Create account"
      introduction="Get started"
      next={next}
      footer={
        <>
          Already registered? <Link href={signInHref}>Sign in</Link>
        </>
      }
    >
      <form action={submit}>
        <CredentialField
          autoComplete="username"
          label="Username"
          name="username"
          placeholder="Choose a username"
        />
        <CredentialField
          autoComplete="new-password"
          hint="Use at least 10 characters, including uppercase and lowercase letters, a number, and a special character."
          label="Password"
          name="password"
          placeholder="Create a password"
          type="password"
        />
        <CredentialField
          autoComplete="new-password"
          label="Confirm Password"
          name="confirm-password"
          placeholder="Repeat your password"
          type="password"
        />
        {state?.error ? (
          <p className={styles.error} role="alert">
            {state.error}
          </p>
        ) : null}
        <button type="submit" disabled={pending || success}>
          {pending || success ? 'Creating account…' : 'Create account'}
        </button>
      </form>
    </AuthCard>
  );
}
