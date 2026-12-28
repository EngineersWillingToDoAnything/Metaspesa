'use client';

import { useToast } from '@/app/(protected)/components/toast-provider';
import { useSearchParams } from 'next/navigation';
import { useCallback, useEffect, useRef, useState } from 'react';

import {
  ShoppingListClient,
  ShoppingListTabsViewModel,
  ShoppingListViewModel,
} from '@/lib/shopping-list';
import {
  MAX_SHOPPING_ITEM_AMOUNT,
  type ShoppingItemUpdateMessage,
  type ShoppingListMessage,
  type ShoppingListSummaryMessage,
} from '@/lib/shopping-list-contracts';
import {
  defaultShoppingListId,
  shoppingListHref,
  shoppingListIdParam,
} from '@/lib/shopping-list/selection';

import { recordListSummary, useRailListSummaries } from './rail-list-summaries';

type ListNameEditor =
  { kind: 'create' } | { kind: 'rename'; id: string; name: string };
type ListDetail = { list: ShoppingListMessage } | { error: string };
type PendingDeletion = { listId: string; name: string; shoppingItemId: string };

export type ShoppingListSeed = Readonly<{
  initialSelectedListId?: string;
  initialShoppingList: ShoppingListMessage;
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

export function useShoppingListController({
  initialSelectedListId,
  initialShoppingList,
  initialShoppingListSummaries,
}: ShoppingListSeed) {
  const requestedListId = shoppingListIdParam(useSearchParams());
  const [client] = useState(() => new ShoppingListClient());
  const [summaries, setSummaries] = useState(initialShoppingListSummaries);
  const [details, setDetails] = useState(
    () =>
      new Map<string, ListDetail>(
        initialSelectedListId
          ? [[initialSelectedListId, { list: initialShoppingList }]]
          : [],
      ),
  );
  const readsInFlight = useRef(new Set<string>());
  const writesInFlight = useRef(new Set<string>());
  const [writingLists, setWritingLists] = useState<ReadonlySet<string>>(
    new Set(),
  );
  const [itemPendingDelete, setItemPendingDelete] = useState<PendingDeletion>();
  const [editor, setEditor] = useState<ListNameEditor>();
  const [nameDraft, setNameDraft] = useState('');
  const [nameError, setNameError] = useState<string>();
  const [isSavingName, setIsSavingName] = useState(false);
  const savingName = useRef(false);
  const { showToast } = useToast();
  const rail = useRailListSummaries();

  const selectedListId = requestedListId ?? defaultShoppingListId(summaries);
  const selectedSummary = summaries.find(
    summary => summary.id === selectedListId,
  );
  const listUnavailable = requestedListId !== undefined && !selectedSummary;
  const detail =
    selectedListId && selectedSummary ? details.get(selectedListId) : undefined;
  const { list: shoppingList } = detail && 'list' in detail ? detail : {};
  const selectedListBusy =
    selectedListId !== undefined && writingLists.has(selectedListId);
  const tabs = summaries.length
    ? new ShoppingListTabsViewModel(summaries, selectedListId).tabs
    : [];

  const setDetail = useCallback((id: string, value: ListDetail | undefined) => {
    setDetails(current => {
      const updated = new Map(current);
      if (value) updated.set(id, value);
      else updated.delete(id);
      return updated;
    });
  }, []);

  const loadList = useCallback(
    (id: string) => {
      if (readsInFlight.current.has(id)) return;
      readsInFlight.current.add(id);
      void client
        .getShoppingList(id)
        .then(list => setDetail(id, { list }))
        .catch((error: unknown) =>
          setDetail(id, {
            error: errorMessage(error, 'Could not load this shopping list.'),
          }),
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

  async function writeList(id: string, write: () => Promise<void>) {
    if (writesInFlight.current.has(id)) return;
    writesInFlight.current.add(id);
    setWritingLists(new Set(writesInFlight.current));
    try {
      await write();
    } finally {
      writesInFlight.current.delete(id);
      setWritingLists(new Set(writesInFlight.current));
    }
  }

  function openNameEditor(nextEditor: ListNameEditor) {
    setNameDraft(nextEditor.kind === 'rename' ? nextEditor.name : '');
    setNameError(undefined);
    setEditor(nextEditor);
  }

  async function refreshSavedList(id: string) {
    try {
      const list = await client.getShoppingList(id);
      const summary = { id, isTemporary: !list.name, name: list.name };
      setDetail(id, { list });
      setSummaries(current => recordListSummary(current, summary));
      rail?.setSummaries(current =>
        recordListSummary(current ?? summaries, summary),
      );
      return true;
    } catch {
      showToast({
        message:
          'The change was saved, but the shopping list could not be refreshed.',
        tone: 'error',
      });
      return false;
    }
  }

  async function createList(name: string) {
    const originalUrl = window.location.href;
    const id = await client.createShoppingList(name);
    const refreshed = await refreshSavedList(id);
    if (window.location.href === originalUrl) {
      if (refreshed) openList(id);
      else window.location.assign(shoppingListHref(id));
    }
    showToast({ message: 'Shopping list created.', tone: 'success' });
  }

  async function renameList(id: string, name: string) {
    const originalUrl = window.location.href;
    const wasImplicitTemporaryList =
      requestedListId === undefined && selectedSummary?.isTemporary;
    await client.renameShoppingList(id, name);
    if (wasImplicitTemporaryList && window.location.href === originalUrl) {
      window.history.replaceState(null, '', shoppingListHref(id));
    }
    await refreshSavedList(id);
  }

  function persistName(target: ListNameEditor, name: string) {
    if (target.kind === 'create') return createList(name);
    const { id } = target;
    if (shoppingList && selectedListId === id) {
      return writeList(id, () => renameList(id, name));
    }
  }

  async function saveName(input: string) {
    const name = input.trim();
    if (!editor || !name || savingName.current) return;
    if (editor.kind === 'rename' && writesInFlight.current.has(editor.id)) {
      return;
    }
    if (editor.kind === 'rename' && name === editor.name.trim()) {
      setEditor(undefined);
      return;
    }

    savingName.current = true;
    setIsSavingName(true);
    setNameError(undefined);
    try {
      await persistName(editor, name);
      setEditor(undefined);
    } catch (error) {
      const message = errorMessage(
        error,
        'Could not save the shopping list name.',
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
    handleConfirmDeleteItem,
    handleCreateList: () => openNameEditor({ kind: 'create' }),
    handleEditListName: () => {
      if (selectedListId && shoppingList && !selectedListBusy) {
        openNameEditor({
          id: selectedListId,
          kind: 'rename',
          name: shoppingList.name ?? '',
        });
      }
    },
    handleRequestDeleteItem: (shoppingItemId: string, name: string) => {
      if (selectedListId) {
        setItemPendingDelete({ listId: selectedListId, name, shoppingItemId });
      }
    },
    handleRetryLoad: () => {
      if (selectedListId) {
        setDetail(selectedListId, undefined);
        loadList(selectedListId);
      }
    },
    handleSelectList: (id: string) => {
      setItemPendingDelete(undefined);
      openList(id);
    },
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
