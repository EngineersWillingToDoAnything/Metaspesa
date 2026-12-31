'use client';

import Link from 'next/link';
import { useActionState, useEffect } from 'react';

import AuthCard from './auth-card';
import CredentialField from './credential-field';
import { authHref } from './destination';
import { displayNamePattern } from './display-name';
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
          autoComplete="name"
          label="Name"
          name="display-name"
          pattern={displayNamePattern}
          placeholder="Your name"
        />
        <CredentialField
          autoComplete="username"
          hint="Letters A-Z, numbers and underscores only."
          label="Username"
          name="username"
          placeholder="Choose a username"
        />
        <CredentialField
          autoComplete="new-password"
          hint="At least 10 characters, including uppercase, lowercase, a digit and a special character."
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
