import Link from 'next/link';
import { useCallback, useEffect, useRef, useState } from 'react';

import RestShoppingApiService, {
  ShoppingApiError,
  type IncomingInvitation,
} from '@/infrastructure/rest-shopping-api-service';
import { shoppingListHref } from '@/lib/shopping-list/selection';

import { InvitationDialog } from './invitation-dialog';
import { useRailListSummaries } from './rail-list-summaries';
import { ShoppingIcon } from './shopping-icon';
import { useInvitationRefresh } from './use-invitation-refresh';

import styles from './invitations.module.css';

type Action = 'accept' | 'decline';
type Response = { invitation: IncomingInvitation; action: Action };
const staleCodes = new Set([
  'ShoppingList.Invitation.Expired',
  'ShoppingList.Invitation.NotFound',
  'ShoppingList.Invitation.AlreadyResolved',
]);

export function InvitationsInbox({ username }: Readonly<{ username: string }>) {
  const refreshSummaries = useRailListSummaries()?.refresh;
  const [open, setOpen] = useState(false);
  const [invitations, setInvitations] = useState<IncomingInvitation[]>();
  const [loadError, setLoadError] = useState(false);
  const [seenError, setSeenError] = useState(false);
  const [confirmation, setConfirmation] = useState<Response>();
  const [completed, setCompleted] = useState<Response>();
  const [pendingListIds, setPendingListIds] = useState<ReadonlySet<string>>(
    () => new Set(),
  );
  const [working, setWorking] = useState(false);
  const [actionError, setActionError] = useState('');
  const request = useRef(0);
  const marking = useRef(new Set<string>());
  const marked = useRef(new Set<string>());

  const reload = useCallback(() => {
    const current = ++request.current;
    return new RestShoppingApiService().getInvitations().then(
      inbox => {
        if (current !== request.current) return;
        setLoadError(false);
        setInvitations(
          inbox.map(invite =>
            marked.current.has(invite.id) ? { ...invite, seen: true } : invite,
          ),
        );
      },
      () => {
        if (current === request.current) setLoadError(true);
      },
    );
  }, []);

  useEffect(() => {
    function onVisible() {
      if (document.visibilityState === 'visible') void reload();
    }
    void reload();
    window.addEventListener('focus', onVisible);
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      window.removeEventListener('focus', onVisible);
      document.removeEventListener('visibilitychange', onVisible);
    };
  }, [reload]);

  useEffect(() => {
    if (!open || !invitations) return;
    const ids = invitations
      .filter(invite => !invite.seen && !marking.current.has(invite.id))
      .map(invite => invite.id);
    if (!ids.length) return;
    for (const id of ids) marking.current.add(id);

    void new RestShoppingApiService()
      .markInvitationsSeen(ids)
      .then(() => {
        for (const id of ids) marked.current.add(id);
        setInvitations(current =>
          current?.map(invite =>
            ids.includes(invite.id) ? { ...invite, seen: true } : invite,
          ),
        );
        setSeenError(false);
      })
      .catch(() => setSeenError(true))
      .finally(() => {
        for (const id of ids) marking.current.delete(id);
      });
  }, [invitations, open]);

  const unread = invitations?.filter(invite => !invite.seen).length ?? 0;
  const acceptedListId =
    completed?.action === 'accept' ? completed.invitation.listId : undefined;
  const hasAccess = Boolean(
    acceptedListId && !pendingListIds.has(acceptedListId),
  );
  const acceptanceMessage =
    hasAccess && completed
      ? `Accepted · You now have access to ${completed.invitation.listName}.`
      : 'Acceptance submitted. It may take a moment for the list to become available.';
  const checkAccess = useCallback(async () => {
    if (!pendingListIds.size) return;
    const summaries = await (refreshSummaries
      ? refreshSummaries()
      : new RestShoppingApiService()
          .getShoppingListSummaries()
          .catch(() => undefined));
    if (summaries?.some(list => pendingListIds.has(list.id))) {
      setPendingListIds(current => {
        const remaining = new Set(current);
        for (const list of summaries) remaining.delete(list.id);
        return remaining;
      });
    }
  }, [pendingListIds, refreshSummaries]);
  useInvitationRefresh(pendingListIds.size > 0, checkAccess);

  function showInbox() {
    if (working) return;
    setOpen(true);
    setConfirmation(undefined);
    setCompleted(current =>
      current?.action === 'accept' ? current : undefined,
    );
    setActionError('');
    void reload();
  }

  async function respond(response: Response) {
    const { action, invitation } = response;
    if (working) return;
    setWorking(true);
    setActionError('');
    const service = new RestShoppingApiService();

    try {
      await service.respondToInvitation(invitation.id, action);
      ++request.current;
      setConfirmation(undefined);
      if (action === 'accept') {
        setPendingListIds(current => new Set(current).add(invitation.listId));
      }
      setCompleted(response);
      setInvitations(current =>
        current?.filter(item =>
          action === 'accept'
            ? item.listId !== invitation.listId
            : item.id !== invitation.id,
        ),
      );
    } catch (failure) {
      if (
        failure instanceof ShoppingApiError &&
        staleCodes.has(failure.code ?? '')
      ) {
        ++request.current;
        setActionError(failure.message);
        setConfirmation(undefined);
        setInvitations(current =>
          current?.filter(item => item.id !== invitation.id),
        );
      } else {
        setActionError(
          'Could not respond to the invitation. Please try again.',
        );
      }
    } finally {
      await reload();
      setWorking(false);
    }
  }

  return (
    <>
      <button
        aria-label={unread ? `Invitations (${unread} unread)` : 'Invitations'}
        className={styles.mail}
        disabled={working}
        onClick={showInbox}
        title="Invitations"
        type="button"
      >
        <ShoppingIcon kind="mail" />
        {unread ? (
          <span aria-hidden="true" className={styles.unread}>
            {unread}
          </span>
        ) : null}
      </button>
      {open ? (
        <InvitationDialog onClose={() => setOpen(false)} title="Invitations">
          <p className={styles.recipient}>
            Recipient · <b>@{username}</b>
          </p>
          {loadError || seenError ? (
            <div className={styles.feedback}>
              <p role="alert">
                {loadError
                  ? 'Could not load invitations.'
                  : 'Could not mark invitations as seen.'}
              </p>
              <button className={styles.outline} onClick={reload} type="button">
                Retry
              </button>
            </div>
          ) : null}
          {actionError ? (
            <p className={styles.error} role="alert">
              {actionError}
            </p>
          ) : null}
          {completed ? (
            <div className={styles.feedback}>
              <output
                className={
                  completed.action === 'accept'
                    ? styles.joined
                    : styles.declined
                }
              >
                {completed.action === 'accept'
                  ? acceptanceMessage
                  : `Declined · ${completed.invitation.listName}.`}
              </output>
              {acceptedListId && hasAccess ? (
                <Link
                  className={styles.primary}
                  href={shoppingListHref(acceptedListId)}
                  onClick={() => {
                    setOpen(false);
                    setCompleted(undefined);
                  }}
                  prefetch={false}
                >
                  Open list
                </Link>
              ) : null}
              {acceptedListId && !hasAccess ? (
                <button
                  className={styles.outline}
                  onClick={checkAccess}
                  type="button"
                >
                  Check access
                </button>
              ) : null}
            </div>
          ) : null}
          {!invitations && !loadError ? (
            <output>Loading invitations…</output>
          ) : null}
          {invitations?.length === 0 && !completed ? (
            <div className={styles.empty}>
              <ShoppingIcon kind="mail" />
              <strong>No invitations yet</strong>
            </div>
          ) : null}
          {invitations?.map(invitation => {
            const action =
              confirmation?.invitation.id === invitation.id
                ? confirmation.action
                : undefined;
            return (
              <article
                aria-label={invitation.listName}
                className={styles.letter}
                key={invitation.id}
              >
                <div className={styles.person}>
                  <span className={styles.stamp}>
                    <ShoppingIcon kind="checkout" />
                  </span>
                  <div>
                    <strong>{invitation.listName}</strong>
                    <small>From @{invitation.senderUsername}</small>
                  </div>
                </div>
                {action ? (
                  <p className={styles.question}>
                    {action === 'accept' ? 'Accept' : 'Decline'} the invitation
                    to {invitation.listName}?
                  </p>
                ) : null}
                <div className={styles.actions}>
                  <button
                    className={styles.outline}
                    disabled={working}
                    onClick={() => {
                      setActionError('');
                      setConfirmation(
                        action ? undefined : { action: 'decline', invitation },
                      );
                    }}
                    type="button"
                  >
                    {action ? 'Cancel' : 'Decline'}
                  </button>
                  <button
                    className={styles.primary}
                    disabled={working}
                    onClick={() =>
                      action
                        ? void respond({ action, invitation })
                        : setConfirmation({ action: 'accept', invitation })
                    }
                    type="button"
                  >
                    {action
                      ? `Confirm ${action === 'accept' ? 'acceptance' : 'decline'}`
                      : 'Accept'}
                  </button>
                </div>
              </article>
            );
          })}
        </InvitationDialog>
      ) : null}
    </>
  );
}
