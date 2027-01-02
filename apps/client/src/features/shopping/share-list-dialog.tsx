import {
  useCallback,
  useEffect,
  useId,
  useState,
  type SubmitEvent,
} from 'react';

import RestShoppingApiService, {
  ShoppingApiError,
  type ListSharing,
} from '@/infrastructure/rest-shopping-api-service';

import { InvitationDialog } from './invitation-dialog';
import { ShoppingIcon } from './shopping-icon';
import { useInvitationRefresh } from './use-invitation-refresh';

import styles from './invitations.module.css';

const serverErrorStatus = 500;
type Shopper = ListSharing['owners'][number];

function Person({ shopper }: Readonly<{ shopper: Shopper }>) {
  const name = shopper.displayName || shopper.username;
  return (
    <>
      <span aria-hidden="true" className={styles.face}>
        {Array.from(name)[0]?.toUpperCase()}
      </span>
      <div>
        <strong>{name}</strong>
        <small>@{shopper.username}</small>
      </div>
    </>
  );
}

export function ShareListDialog({
  listId,
  listName,
  onClose,
}: Readonly<{ listId: string; listName: string; onClose: () => void }>) {
  const usernameInput = useId();
  const [username, setUsername] = useState('');
  const [sharing, setSharing] = useState<ListSharing>();
  const [loadError, setLoadError] = useState(false);
  const [sending, setSending] = useState(false);
  const [sent, setSent] = useState<{
    username: string;
    previousIds: ReadonlySet<string>;
  }>();
  const [sendError, setSendError] = useState('');

  const reload = useCallback(
    () =>
      new RestShoppingApiService().getListSharing(listId).then(
        result => {
          setSharing(result);
          setLoadError(false);
        },
        () => setLoadError(true),
      ),
    [listId],
  );

  useEffect(() => {
    void reload();
  }, [reload]);

  const delivered =
    sent &&
    sharing?.invitations.some(
      invitation =>
        invitation.recipient.username.toLowerCase() === sent.username &&
        !sent.previousIds.has(invitation.id),
    );
  const waitingForDelivery = Boolean(sent && !delivered);
  useInvitationRefresh(waitingForDelivery, reload);

  async function send(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    if (sending || !sharing || !username.trim()) return;
    setSending(true);
    setSent(undefined);
    setSendError('');
    try {
      await new RestShoppingApiService().inviteShopper(listId, username);
      setUsername('');
      setSent({
        previousIds: new Set(
          sharing.invitations.map(invitation => invitation.id),
        ),
        username: username.trim().replace(/^@/, '').trim().toLowerCase(),
      });
      await reload();
    } catch (failure) {
      setSendError(
        failure instanceof ShoppingApiError &&
          failure.status < serverErrorStatus
          ? failure.message
          : 'Could not send the invitation. Please try again.',
      );
    } finally {
      setSending(false);
    }
  }

  return (
    <InvitationDialog onClose={onClose} title="Share list">
      <strong className={styles.shareName}>
        <ShoppingIcon kind="checkout" />
        {listName}
      </strong>
      <form className={styles.sendForm} onSubmit={send}>
        <label htmlFor={usernameInput}>Invite by username</label>
        <div className={styles.inviteRow}>
          <div className={styles.username}>
            <span aria-hidden="true">@</span>
            <input
              aria-describedby={`${usernameInput}-hint`}
              autoCapitalize="none"
              autoComplete="off"
              id={usernameInput}
              maxLength={256}
              onChange={event => {
                setUsername(event.target.value);
                setSendError('');
                setSent(undefined);
              }}
              placeholder="Username"
              readOnly={sending}
              required
              spellCheck={false}
              value={username}
            />
          </div>
          <button
            className={styles.primary}
            disabled={sending || !sharing || !username.trim()}
            type="submit"
          >
            {sending ? 'Inviting…' : 'Invite'}
          </button>
        </div>
        <small id={`${usernameInput}-hint`}>
          Invitations expire after one day.
        </small>
        {sendError ? (
          <p className={styles.error} role="alert">
            {sendError}
          </p>
        ) : null}
        {delivered ? (
          <output className={styles.joined}>Invitation sent.</output>
        ) : null}
        {waitingForDelivery ? (
          <div className={styles.feedback}>
            <output className={styles.joined}>
              Invitation queued. It may take a moment to appear.
            </output>
            <button className={styles.outline} onClick={reload} type="button">
              Refresh sharing
            </button>
          </div>
        ) : null}
      </form>
      {loadError ? (
        <div className={styles.feedback}>
          <p role="alert">Could not load list sharing.</p>
          <button className={styles.outline} onClick={reload} type="button">
            Retry
          </button>
        </div>
      ) : null}
      {!sharing && !loadError ? <output>Loading list sharing…</output> : null}
      {sharing ? (
        <>
          <section aria-label="Owners" className={styles.section}>
            <h3>Owners</h3>
            <ul>
              {sharing.owners.map(owner => (
                <li className={styles.person} key={owner.username}>
                  <Person shopper={owner} />
                </li>
              ))}
            </ul>
          </section>
          {sharing.invitations.length ? (
            <section aria-label="Sent invitations" className={styles.section}>
              <h3>Sent invitations</h3>
              <ul>
                {sharing.invitations.map(invitation => (
                  <li className={styles.person} key={invitation.id}>
                    <Person shopper={invitation.recipient} />
                    <b className={styles.badge} data-status={invitation.status}>
                      {invitation.status}
                    </b>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
        </>
      ) : null}
    </InvitationDialog>
  );
}
