'use client';

import { useEffect, useRef, useState } from 'react';

import { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

import styles from './catalogue.module.css';

type Props = {
  isOpen: boolean;
  productName?: string;
  shoppingListSummaries: ShoppingListSummaryMessage[];
  onClose: () => void;
  onCreateList: () => void;
  onSelectList: (listId: string) => void;
};

function listLabel(summary: ShoppingListSummaryMessage): string {
  return summary.name && summary.name.length > 0
    ? summary.name
    : 'Temporary List';
}

export default function AddToListModal({
  isOpen,
  onClose,
  onCreateList,
  onSelectList,
  productName,
  shoppingListSummaries,
}: Readonly<Props>) {
  const [selectedListId, setSelectedListId] = useState<string>();
  const dialogRef = useRef<HTMLDialogElement>(null);
  const hasShoppingLists = shoppingListSummaries.length > 0;
  const selectedId = selectedListId ?? shoppingListSummaries[0]?.id;

  useEffect(() => {
    const dialog = dialogRef.current;
    if (isOpen && dialog) {
      dialog.setAttribute('closedby', 'any');
      dialog.showModal();
    }
  }, [isOpen]);

  if (!isOpen) {
    return null;
  }

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby="catalogue-add-title"
      className={styles.addDialog}
      onClose={onClose}
    >
      <div className="flex flex-col gap-6">
        <div className="flex items-center justify-between gap-4">
          <div>
            <h3
              id="catalogue-add-title"
              className="font-headline-md text-headline-md text-on-surface"
            >
              Add to List
            </h3>
            {productName && (
              <p className="mt-1 font-body-md text-sm text-on-surface-variant">
                {productName}
              </p>
            )}
          </div>
          <button
            aria-label="Close add to list modal"
            className="flex size-8 items-center justify-center rounded-full text-outline transition-colors hover:bg-surface-container hover:text-on-surface"
            type="button"
            onClick={() => dialogRef.current?.close()}
          >
            <span aria-hidden="true" className="material-symbols-outlined">
              close
            </span>
          </button>
        </div>

        {hasShoppingLists ? (
          <div className="flex max-h-75 flex-col gap-2 overflow-y-auto pr-2">
            {shoppingListSummaries
              .toSorted((a, b) => {
                // eslint-disable-next-line @typescript-eslint/no-magic-numbers
                if (!a.name) return -1;
                if (!b.name) return 1;
                return a.name.localeCompare(b.name);
              })
              .map(summary => {
                const { id } = summary;
                const selected = selectedId === id;

                return (
                  <label
                    key={id}
                    className={`flex cursor-pointer items-center gap-3 rounded-xl border p-3 transition-colors ${
                      selected
                        ? 'border-primary bg-primary-container/20'
                        : 'border-outline-variant bg-surface-container-lowest hover:bg-surface-container'
                    }`}
                  >
                    <input
                      checked={selected}
                      className="accent-primary"
                      name="shopping-list"
                      type="radio"
                      value={id}
                      onChange={() => setSelectedListId(id)}
                    />
                    <span className="font-label-md text-label-md text-on-surface">
                      {listLabel(summary)}
                    </span>
                  </label>
                );
              })}
          </div>
        ) : (
          <div className="rounded-xl border border-dashed border-outline-variant bg-surface-container-low p-4 text-center">
            <span className="material-symbols-outlined text-[32px] text-primary">
              playlist_add
            </span>
            <p className="mt-2 font-label-md text-label-md text-on-surface">
              Create a shopping list to assign this item.
            </p>
          </div>
        )}

        <button
          className="flex w-full items-center justify-center gap-2 rounded-full btn-gradient px-4 py-3 font-label-md text-label-md text-on-primary-fixed-variant transition-opacity hover:opacity-90"
          type="button"
          onClick={() => {
            dialogRef.current?.close();
            if (hasShoppingLists && selectedId) {
              onSelectList(selectedId);
            } else {
              onCreateList();
            }
          }}
        >
          <span className="material-symbols-outlined icon-fill text-[20px]">
            {hasShoppingLists ? 'add_shopping_cart' : 'add'}
          </span>
          {hasShoppingLists ? 'Add to list' : 'Create shopping list'}
        </button>
      </div>
    </dialog>
  );
}
