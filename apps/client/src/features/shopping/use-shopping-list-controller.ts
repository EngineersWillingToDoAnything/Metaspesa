'use client';

import { useToast } from '@/app/(protected)/components/toast-provider';
import { useSearchParams } from 'next/navigation';
import { useCallback, useEffect, useRef, useState } from 'react';

import { ShoppingApiError } from '@/infrastructure/rest-shopping-api-service';
import {
  ShoppingListClient,
  ShoppingListTabsViewModel,
  ShoppingListViewModel,
} from '@/lib/shopping-list';
import {
  MAX_SHOPPING_ITEM_AMOUNT,
  defaultShoppingListAppearance,
  type ShoppingItemUpdateMessage,
  type ShoppingListAppearance,
  type ShoppingListMessage,
  type ShoppingListSummaryMessage,
  type ShoppingListUpdateMessage,
} from '@/lib/shopping-list-contracts';
import {
  defaultShoppingListId,
  shoppingListHref,
  shoppingListIdParam,
} from '@/lib/shopping-list/selection';

import {
  getCheckoutActivity,
  runCheckout,
  useCheckoutActivity,
  type ListDetail,
} from './checkout-activity';
import { recordListSummary, useRailListSummaries } from './rail-list-summaries';

type ListNameEditor =
  | { kind: 'create' }
  | ({ kind: 'rename'; id: string; name: string } & ShoppingListAppearance);
type PendingDeletion = { listId: string; name: string; shoppingItemId: string };
type CachedListDetail = {
  checkoutRead?: ReturnType<typeof getCheckoutActivity>;
  detail?: ListDetail;
};

const checkoutRejectedStatus = {
  badRequest: 400,
  forbidden: 403,
  notFound: 404,
  unauthorized: 401,
};
const checkoutRejectedStatuses = new Set(Object.values(checkoutRejectedStatus));
const checkoutEmptyStatus = 409;

export type ShoppingListSeed = Readonly<{
  initialCheckout?: boolean;
  initialSelectedListId?: string;
  initialShoppingList?: ShoppingListMessage;
  initialShoppingListSummaries: ShoppingListSummaryMessage[];
}>;

function errorMessage(error: unknown, fallback: string) {
  return error instanceof Error ? error.message : fallback;
}

function openList(id: string) {
  const href = shoppingListHref(id);
  if (href !== window.location.pathname + window.location.search) {
    window.history.pushState(null, '', href);
  }
}

function checkoutChecksCleared(
  previous: ShoppingListMessage,
  refreshed: ShoppingListMessage,
) {
  const items = new Map(
    refreshed.products.map(item => [item.shoppingItemId, item]),
  );
  return (
    refreshed.products.length === previous.products.length &&
    previous.products.every(item => {
      const current = items.get(item.shoppingItemId);
      return (
        current?.amount === item.amount && (!item.checked || !current.checked)
      );
    })
  );
}

export function useShoppingListController({
  initialCheckout,
  initialSelectedListId,
  initialShoppingList,
  initialShoppingListSummaries,
}: ShoppingListSeed) {
  const requestedListId = shoppingListIdParam(useSearchParams());
  const [client] = useState(() => new ShoppingListClient());
  const [localSummaries, setLocalSummaries] = useState(
    initialShoppingListSummaries,
  );
  const [details, setDetails] = useState(
    () =>
      new Map<string, CachedListDetail>(
        initialSelectedListId && initialShoppingList
          ? [[initialSelectedListId, { detail: { list: initialShoppingList } }]]
          : [],
      ),
  );
  const readsInFlight = useRef(new Set<string>());
  const observedCheckouts = useRef(new Set<string>());
  const writesInFlight = useRef(new Set<string>());
  const [writingLists, setWritingLists] = useState<ReadonlySet<string>>(
    new Set(),
  );
  const [itemPendingDelete, setItemPendingDelete] = useState<PendingDeletion>();
  const [checkoutListId, setCheckoutListId] = useState(
    initialCheckout ? initialSelectedListId : undefined,
  );
  const [editor, setEditor] = useState<ListNameEditor>();
  const [nameDraft, setNameDraft] = useState('');
  const [nameError, setNameError] = useState<string>();
  const [isSavingName, setIsSavingName] = useState(false);
  const savingName = useRef(false);
  const { showToast } = useToast();
  const rail = useRailListSummaries();
  const summaries = rail?.summaries ?? localSummaries;

  const initialSelection = summaries.find(
    summary => summary.id === initialSelectedListId,
  );
  const selectedListId =
    requestedListId ?? initialSelection?.id ?? defaultShoppingListId(summaries);
  const checkoutActivity = useCheckoutActivity(selectedListId);
  const selectedSummary = summaries.find(
    summary => summary.id === selectedListId,
  );
  const listUnavailable = requestedListId !== undefined && !selectedSummary;
  const cachedDetail =
    selectedListId && selectedSummary ? details.get(selectedListId) : undefined;
  const checkoutDetail = checkoutActivity.detail;
  const needsCheckoutRead =
    checkoutDetail &&
    'error' in checkoutDetail &&
    cachedDetail?.checkoutRead !== checkoutActivity;
  const detail = needsCheckoutRead ? checkoutDetail : cachedDetail?.detail;
  const { list: shoppingList } = detail && 'list' in detail ? detail : {};
  const selectedListBusy =
    checkoutActivity.pending ||
    (selectedListId !== undefined && writingLists.has(selectedListId));
  const tabs = summaries.length
    ? new ShoppingListTabsViewModel(summaries, selectedListId).tabs
    : [];

  const setDetail = useCallback(
    (
      id: string,
      value: ListDetail | undefined,
      checkoutRead?: CachedListDetail['checkoutRead'],
    ) => {
      setDetails(current =>
        new Map(current).set(id, {
          checkoutRead: checkoutRead ?? current.get(id)?.checkoutRead,
          detail: value,
        }),
      );
    },
    [],
  );

  const loadList = useCallback(
    (id: string) => {
      if (readsInFlight.current.has(id)) return;
      const checkoutRead = getCheckoutActivity(id);
      readsInFlight.current.add(id);
      void client
        .getShoppingList(id)
        .then(list => {
          if (list.id !== id) {
            throw new Error('Could not load this shopping list.');
          }
          setDetail(id, { list }, checkoutRead);
        })
        .catch((error: unknown) =>
          setDetail(
            id,
            {
              error: errorMessage(error, 'Could not load this shopping list.'),
            },
            checkoutRead,
          ),
        )
        .finally(() => readsInFlight.current.delete(id));
    },
    [client, setDetail],
  );

  useEffect(() => {
    if (selectedListId && selectedSummary && !detail) {
      loadList(selectedListId);
    }
  }, [detail, loadList, selectedListId, selectedSummary]);

  useEffect(() => {
    if (!selectedListId) return;
    if (checkoutActivity.pending) {
      observedCheckouts.current.add(selectedListId);
      return;
    }
    if (
      observedCheckouts.current.delete(selectedListId) &&
      checkoutActivity.detail &&
      'list' in checkoutActivity.detail
    ) {
      setDetail(selectedListId, checkoutActivity.detail);
    }
  }, [checkoutActivity, selectedListId, setDetail]);

  async function writeList(id: string, write: () => Promise<void>) {
    if (writesInFlight.current.has(id) || getCheckoutActivity(id).pending) {
      return;
    }
    writesInFlight.current.add(id);
    setWritingLists(new Set(writesInFlight.current));
    try {
      await write();
    } finally {
      writesInFlight.current.delete(id);
      setWritingLists(new Set(writesInFlight.current));
    }
  }

  function openCheckout() {
    if (!selectedListId || !shoppingList || selectedListBusy) return;
    if (!shoppingList.products.some(item => item.checked)) return;

    setItemPendingDelete(undefined);
    setCheckoutListId(selectedListId);
  }

  async function submitCheckout() {
    const id = selectedListId;
    if (!id || id !== checkoutListId || !shoppingList) return;
    if (getCheckoutActivity(id) !== checkoutActivity) return;
    if (!shoppingList.products.some(item => item.checked)) return;
    if (writesInFlight.current.has(id)) return;

    await runCheckout(id, async () => {
      let failure: string | undefined;
      try {
        await client.checkoutShoppingList(id);
      } catch (error) {
        if (
          error instanceof ShoppingApiError &&
          checkoutRejectedStatuses.has(error.status)
        ) {
          showToast({ message: error.message, tone: 'error' });
          return;
        }
        failure =
          error instanceof ShoppingApiError &&
          error.status === checkoutEmptyStatus
            ? 'No checked items to checkout.'
            : 'Could not confirm checkout. Review the refreshed list before trying again.';
      }

      if (!failure) {
        showToast({ message: 'Checkout submitted', tone: 'success' });
      }

      try {
        const list = await client.getShoppingList(id);
        if (list.id !== id) {
          throw new Error('Checkout refreshed a different list.');
        }
        if (!failure && !checkoutChecksCleared(shoppingList, list)) {
          throw new Error(
            'The shopping list did not reflect the accepted checkout.',
          );
        }
        if (failure) showToast({ message: failure, tone: 'error' });
        else closeCheckout(id);
        const refreshedDetail = { list };
        setDetail(id, refreshedDetail);
        return refreshedDetail;
      } catch {
        const refreshedDetail = {
          error: failure
            ? 'Could not refresh the shopping list after checkout. Reload it before trying again.'
            : 'Checkout submitted. Reload this shopping list to see the latest checks.',
        };
        setDetail(id, refreshedDetail);
        closeCheckout(id);
        return refreshedDetail;
      }
    });
  }

  function closeCheckout(id: string) {
    setCheckoutListId(current => (current === id ? undefined : current));
    const url = new URL(window.location.href);
    if (
      url.pathname === '/shopping' &&
      shoppingListIdParam(url.searchParams) === id &&
      url.searchParams.has('checkout')
    ) {
      window.history.replaceState(null, '', shoppingListHref(id));
    }
  }

  function openNameEditor(nextEditor: ListNameEditor) {
    setNameDraft(nextEditor.kind === 'rename' ? nextEditor.name : '');
    setNameError(undefined);
    setEditor(nextEditor);
  }

  async function refreshSavedList(
    id: string,
    appearance?: Partial<ShoppingListAppearance>,
  ) {
    const refreshedSummaries = rail?.refresh();
    let detailLoaded = false;
    try {
      const list = await client.getShoppingList(id);
      setDetail(id, { list });
      if (!rail) {
        setLocalSummaries(current =>
          recordListSummary(current, {
            ...defaultShoppingListAppearance,
            coOwnerLabels: [],
            ...current.find(summary => summary.id === id),
            ...appearance,
            id,
            itemCount: list.products.length,
            name: list.name,
          }),
        );
      }
      detailLoaded = true;
    } catch {
      showToast({
        message:
          'The change was saved, but the shopping list could not be refreshed.',
        tone: 'error',
      });
    }
    return rail
      ? Boolean((await refreshedSummaries)?.some(summary => summary.id === id))
      : detailLoaded;
  }

  async function createList(name: string, appearance: ShoppingListAppearance) {
    const originalUrl = window.location.href;
    const id = await client.createShoppingList(name, appearance);
    const refreshed = await refreshSavedList(id, appearance);
    if (window.location.href === originalUrl) {
      if (refreshed) openList(id);
      else window.location.assign(shoppingListHref(id));
    }
    showToast({ message: 'Shopping list created.', tone: 'success' });
  }

  async function patchList(id: string, changes: ShoppingListUpdateMessage) {
    const originalUrl = window.location.href;
    const wasImplicitSelection = requestedListId === undefined;
    await client.updateShoppingList(id, changes);
    if (wasImplicitSelection && window.location.href === originalUrl) {
      window.history.replaceState(null, '', shoppingListHref(id));
    }
    await refreshSavedList(id, changes);
  }

  async function saveName(input: string, appearance: ShoppingListAppearance) {
    const name = input.trim();
    if (!editor || !name || savingName.current) return;
    if (editor.kind === 'rename' && writesInFlight.current.has(editor.id)) {
      return;
    }
    const changes: ShoppingListUpdateMessage = {};
    if (editor.kind === 'rename') {
      if (name !== editor.name.trim()) changes.name = name;
      if (appearance.icon !== editor.icon) {
        changes.icon = appearance.icon;
      }
      if (appearance.color !== editor.color) {
        changes.color = appearance.color;
      }
      if (Object.keys(changes).length === 0) {
        setEditor(undefined);
        return;
      }
    }

    savingName.current = true;
    setIsSavingName(true);
    setNameError(undefined);
    try {
      if (editor.kind === 'create') {
        await createList(name, appearance);
      } else if (shoppingList && selectedListId === editor.id) {
        await writeList(editor.id, () => patchList(editor.id, changes));
      }
      setEditor(undefined);
    } catch (error) {
      const message = errorMessage(
        error,
        'Could not save the shopping list details.',
      );
      if (window.location.pathname === '/shopping') setNameError(message);
      else showToast({ message, tone: 'error' });
    } finally {
      savingName.current = false;
      setIsSavingName(false);
    }
  }

  async function updateItems(
    id: string,
    previous: ShoppingListMessage,
    products: ShoppingListMessage['products'],
    save: () => Promise<void>,
    failureMessage: string,
    successMessage?: string,
  ) {
    await writeList(id, async () => {
      setDetail(id, { list: { ...previous, products } });
      try {
        await save();
      } catch (error) {
        setDetail(id, { list: previous });
        showToast({
          message: errorMessage(error, failureMessage),
          tone: 'error',
        });
        return;
      }

      if (successMessage) {
        showToast({ message: successMessage, tone: 'success' });
      }
      if (products.length !== previous.products.length) void rail?.refresh();
      try {
        setDetail(id, { list: await client.getShoppingList(id) });
      } catch {
        showToast({
          message:
            'The change was saved, but the shopping list could not be refreshed.',
          tone: 'error',
        });
      }
    });
  }

  async function handleConfirmDeleteItem() {
    if (
      !itemPendingDelete ||
      !shoppingList ||
      itemPendingDelete.listId !== selectedListId
    ) {
      return;
    }
    const { listId, name, shoppingItemId } = itemPendingDelete;
    setItemPendingDelete(undefined);
    await updateItems(
      listId,
      shoppingList,
      shoppingList.products.filter(
        product => product.shoppingItemId !== shoppingItemId,
      ),
      () => client.removeItem(listId, shoppingItemId),
      'Could not delete item.',
      `${name} deleted.`,
    );
  }

  async function updateItem(
    shoppingItemId: string,
    update: ShoppingItemUpdateMessage,
  ) {
    if (!selectedListId || !shoppingList) return;
    await updateItems(
      selectedListId,
      shoppingList,
      shoppingList.products.map(product =>
        product.shoppingItemId === shoppingItemId
          ? { ...product, ...update }
          : product,
      ),
      () => client.updateItem(selectedListId, shoppingItemId, update),
      'Could not update item.',
    );
  }

  const visibleEditor =
    editor?.kind === 'create' || editor?.id === selectedListId
      ? editor
      : undefined;

  return {
    checkoutOpen:
      checkoutListId !== undefined && checkoutListId === selectedListId,
    detailError: detail && 'error' in detail ? detail.error : undefined,
    handleCancelDeleteItem: () => setItemPendingDelete(undefined),
    handleChangeItemAmount: (id: string, amount: number) => {
      if (
        Number.isInteger(amount) &&
        amount > 0 &&
        amount <= MAX_SHOPPING_ITEM_AMOUNT
      ) {
        return updateItem(id, { amount });
      }
    },
    handleCloseCheckout: () => {
      if (checkoutListId) closeCheckout(checkoutListId);
    },
    handleConfirmDeleteItem,
    handleCreateList: () => openNameEditor({ kind: 'create' }),
    handleEditListName: () => {
      if (selectedSummary && shoppingList && !selectedListBusy) {
        openNameEditor({
          color: selectedSummary.color,
          icon: selectedSummary.icon,
          id: selectedSummary.id,
          kind: 'rename',
          name: selectedSummary.name,
        });
      }
    },
    handleOpenCheckout: openCheckout,
    handleRequestDeleteItem: (shoppingItemId: string, name: string) => {
      if (selectedListId) {
        setItemPendingDelete({ listId: selectedListId, name, shoppingItemId });
      }
    },
    handleRetryLoad: () => {
      if (selectedListId && !readsInFlight.current.has(selectedListId)) {
        setDetail(
          selectedListId,
          undefined,
          getCheckoutActivity(selectedListId),
        );
        loadList(selectedListId);
      }
    },
    handleSelectList: (id: string) => {
      setItemPendingDelete(undefined);
      setCheckoutListId(undefined);
      openList(id);
    },
    handleSubmitCheckout: submitCheckout,
    handleToggleItemChecked: (id: string, checked: boolean) =>
      updateItem(id, { checked }),
    isLoading: Boolean(selectedSummary && !detail),
    isSavingName,
    itemPendingDelete:
      itemPendingDelete?.listId === selectedListId
        ? itemPendingDelete?.shoppingItemId
        : undefined,
    listUnavailable,
    nameEditor: visibleEditor && {
      appearance: visibleEditor.kind === 'rename' ? visibleEditor : undefined,
      error: nameError,
      isSaving: isSavingName,
      kind: visibleEditor.kind,
      name: nameDraft,
      onCancel: () => setEditor(undefined),
      onChangeName: setNameDraft,
      onConfirm: saveName,
    },
    selectedListBusy,
    tabs,
    viewModel: shoppingList
      ? new ShoppingListViewModel(shoppingList)
      : undefined,
  };
}
