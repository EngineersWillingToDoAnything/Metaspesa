import { useState } from 'react';

import type { ShoppingListTabViewModel } from '@/lib/shopping-list';

import { ListSwitcher } from './list-switcher';
import { ShareListDialog } from './share-list-dialog';
import { ShoppingIcon } from './shopping-icon';

import invitationStyles from './invitations.module.css';
import styles from './shopping.module.css';

export function ListHeader({
  canEdit,
  isBusy,
  isSavingName,
  label,
  onCreateList,
  onEditListName,
  onSelectList,
  tabs,
}: Readonly<{
  canEdit: boolean;
  isBusy: boolean;
  isSavingName: boolean;
  label: string;
  onCreateList: () => void;
  onEditListName: () => void;
  onSelectList: (id: string) => void;
  tabs: ShoppingListTabViewModel[];
}>) {
  const [sharingListId, setSharingListId] = useState<string>();
  const activeListId = tabs.find(tab => tab.active)?.id;
  return (
    <header className={styles.header}>
      <ListSwitcher
        isSavingName={isSavingName}
        label={label}
        tabs={tabs}
        onCreateList={onCreateList}
        onSelectList={onSelectList}
      />
      {canEdit && activeListId ? (
        <div className={invitationStyles.listActions}>
          <button
            aria-label="List details"
            className={styles.iconButton}
            disabled={isSavingName || isBusy}
            title="List details"
            type="button"
            onClick={onEditListName}
          >
            <ShoppingIcon kind="edit" />
          </button>
          <button
            aria-label="Share list"
            className={invitationStyles.outline}
            onClick={() => setSharingListId(activeListId)}
            title="Share list"
            type="button"
          >
            <ShoppingIcon kind="share" /> Share
          </button>
        </div>
      ) : null}
      {activeListId && sharingListId === activeListId ? (
        <ShareListDialog
          key={activeListId}
          listId={activeListId}
          listName={label}
          onClose={() => setSharingListId(undefined)}
        />
      ) : null}
    </header>
  );
}
