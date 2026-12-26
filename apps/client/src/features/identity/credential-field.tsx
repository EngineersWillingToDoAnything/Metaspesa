import { useState } from 'react';

import styles from './field-notes.module.css';

export default function CredentialField({
  autoComplete,
  label,
  name,
  type = 'text',
}: Readonly<{
  autoComplete: 'username' | 'current-password' | 'new-password';
  label: string;
  name: string;
  type?: 'text' | 'password';
}>) {
  const [value, setValue] = useState('');
  return (
    <label className={styles.field}>
      {label}
      <input
        autoComplete={autoComplete}
        autoCapitalize="none"
        spellCheck={false}
        name={name}
        onChange={event => setValue(event.target.value)}
        required
        type={type}
        value={value}
      />
    </label>
  );
}
