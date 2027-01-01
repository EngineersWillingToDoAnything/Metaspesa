import { useToast } from '@/app/(protected)/components/toast-provider';
import { InvitationsInbox } from '@/features/shopping/invitations-inbox';
import { useId, useRef, useState, type SubmitEvent } from 'react';

import RestAuthService from '@/infrastructure/rest-auth-service';
import type { ShopperProfile } from '@/lib/auth-contracts';
import { getAuthErrorMessage } from '@/lib/auth-errors';

import { clearBrowserSignIn } from './browser-sign-in';
import { displayNamePattern } from './display-name';

import styles from './field-notes.module.css';

export default function ShopperAccountTools({
  profile,
}: Readonly<{ profile?: ShopperProfile }>) {
  const { showToast } = useToast();
  const editorId = useId();
  const editor = useRef<HTMLDialogElement>(null);
  const [savedName, setSavedName] = useState(profile?.displayName);
  const [name, setName] = useState(savedName ?? '');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const [signingOut, setSigningOut] = useState(false);
  const invalid = !name.trim();

  async function saveName(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    if (invalid || saving || signingOut) return;

    setSaving(true);
    setError('');
    const displayName = name.trim();
    try {
      await new RestAuthService().updateDisplayName(displayName);
      setSavedName(displayName);
      editor.current?.hidePopover();
    } catch (failure) {
      setError(
        getAuthErrorMessage(failure, 'Could not save your display name.'),
      );
    } finally {
      setSaving(false);
    }
  }

  async function signOut() {
    if (signingOut || saving) return;
    setSigningOut(true);
    try {
      await new RestAuthService().signOut();
      clearBrowserSignIn();
      window.location.replace('/auth/login');
    } catch (failure) {
      showToast({
        message: getAuthErrorMessage(
          failure,
          'Could not sign out. Please try again.',
        ),
        tone: 'error',
      });
      setSigningOut(false);
    }
  }

  return (
    <div className={styles.accountTools}>
      {profile ? (
        <>
          <button
            aria-label="Edit display name"
            className={styles.editName}
            disabled={saving || signingOut}
            onClick={() => {
              if (!editor.current?.matches(':popover-open')) {
                setName(savedName ?? '');
                setError('');
              }
            }}
            popoverTarget={editorId}
            title="Edit display name"
            type="button"
          >
            <span className={styles.accountIdentity}>
              <strong>{savedName}</strong>
              <span className={styles.editingLabel}>Edit name</span>
              <small>@{profile.username}</small>
            </span>
            <svg
              aria-hidden="true"
              fill="none"
              stroke="currentColor"
              viewBox="0 0 24 24"
            >
              <path
                className={styles.mobileEditIcon}
                d="M14 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0ZM2 20v-1a6 6 0 0 1 6-6h3M13 18l7-7 2 2-7 7-3 1z"
              />
              <path
                className={styles.railEditIcon}
                d="M15 5l4 4M4 20l5-1L21 7l-4-4L5 15z"
              />
            </svg>
          </button>
          <dialog
            aria-labelledby={`${editorId}-title`}
            className={styles.nameEditor}
            id={editorId}
            popover="auto"
            ref={editor}
          >
            <form onSubmit={saveName}>
              <div className={styles.nameHeading}>
                <h2 id={`${editorId}-title`}>Edit name</h2>
                <span>@{profile.username}</span>
              </div>
              <label htmlFor={`${editorId}-input`}>Display name</label>
              <input
                aria-describedby={`${editorId}-message`}
                autoComplete="name"
                id={`${editorId}-input`}
                onChange={event => {
                  setName(event.target.value);
                  setError('');
                }}
                pattern={displayNamePattern}
                placeholder="Your name"
                readOnly={saving}
                required
                value={name}
              />
              <small
                id={`${editorId}-message`}
                role={error || invalid ? 'alert' : undefined}
              >
                {error ||
                  (invalid
                    ? 'Enter a name to continue.'
                    : 'Your username stays the same.')}
              </small>
              <button disabled={invalid || saving || signingOut} type="submit">
                {saving ? 'Saving...' : 'Done'}
              </button>
            </form>
          </dialog>
        </>
      ) : null}
      {profile ? <InvitationsInbox username={profile.username} /> : null}
      <button
        aria-label="Sign out"
        className={styles.signOut}
        disabled={saving || signingOut}
        onClick={signOut}
        title="Sign out"
        type="button"
      >
        <svg
          aria-hidden="true"
          fill="none"
          stroke="currentColor"
          viewBox="0 0 24 24"
        >
          <path d="M10 4H4v16h6M9 12h12m-5-5 5 5-5 5" />
        </svg>
      </button>
    </div>
  );
}
