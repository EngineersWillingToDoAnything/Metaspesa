import { useId, useState } from 'react';

import styles from './field-notes.module.css';

export default function CredentialField({
  autoComplete,
  hint,
  label,
  name,
  placeholder,
  type = 'text',
}: Readonly<{
  autoComplete: 'username' | 'current-password' | 'new-password';
  hint?: string;
  label: string;
  name: string;
  placeholder: string;
  type?: 'text' | 'password';
}>) {
  const [value, setValue] = useState('');
  const hintId = useId();
  return (
    <div className={styles.field}>
      <label className={styles.field}>
        {label}
        <input
          aria-describedby={hint ? hintId : undefined}
          autoComplete={autoComplete}
          autoCapitalize="none"
          spellCheck={false}
          name={name}
          onChange={event => setValue(event.target.value)}
          placeholder={placeholder}
          required
          type={type}
          value={value}
        />
      </label>
      {hint ? (
        <small className={styles.fieldHint} id={hintId}>
          {hint}
        </small>
      ) : null}
    </div>
  );
}
