import { useEffect, useId, useRef, type ReactNode } from 'react';

import styles from './invitations.module.css';

export function InvitationDialog({
  children,
  onClose,
  title,
}: Readonly<{ children: ReactNode; onClose: () => void; title: string }>) {
  const heading = useId();
  const dialog = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialog.current?.showModal();
  }, []);

  return (
    <dialog
      aria-labelledby={heading}
      className={styles.dialog}
      closedby="any"
      onClose={onClose}
      ref={dialog}
    >
      <header className={styles.heading}>
        <h2 id={heading}>{title}</h2>
        <button
          aria-label="Close"
          className={styles.close}
          onClick={() => dialog.current?.close()}
          type="button"
        >
          <span aria-hidden="true">×</span>
        </button>
      </header>
      {children}
    </dialog>
  );
}
