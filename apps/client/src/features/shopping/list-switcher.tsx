import { useId, useRef, useState, type MouseEvent } from 'react';

import type { ShoppingListTabViewModel } from '@/lib/shopping-list';
import { shoppingListHref } from '@/lib/shopping-list/selection';

import styles from './shopping.module.css';

function ListChoice({
  onSelect,
  tab,
}: Readonly<{
  onSelect: (id: string) => void;
  tab: ShoppingListTabViewModel;
}>) {
  const { active, id, label } = tab;
  if (!id) return null;

  function followList(event: MouseEvent<HTMLAnchorElement>, listId: string) {
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) {
      return;
    }
    event.preventDefault();
    onSelect(listId);
  }

  return (
    <li>
      <a
        aria-current={active ? 'page' : undefined}
        className={styles.choice}
        href={shoppingListHref(id)}
        onClick={event => followList(event, id)}
      >
        {label}
      </a>
    </li>
  );
}

export function ListChoices({
  onSelect,
  tabs,
}: Readonly<{
  onSelect: (id: string) => void;
  tabs: ShoppingListTabViewModel[];
}>) {
  if (!tabs.length) return null;
  return (
    <ul className={styles.listChoices}>
      {tabs.map(tab => (
        <ListChoice key={tab.id} onSelect={onSelect} tab={tab} />
      ))}
    </ul>
  );
}

export function ListSwitcher({
  isSavingName,
  label,
  onCreateList,
  onSelectList,
  tabs,
}: Readonly<{
  isSavingName: boolean;
  label: string;
  onCreateList: () => void;
  onSelectList: (id: string) => void;
  tabs: ShoppingListTabViewModel[];
}>) {
  const choicesId = useId();
  const trigger = useRef<HTMLButtonElement>(null);
  const [isOpen, setIsOpen] = useState(false);

  function closeChoices() {
    setIsOpen(false);
    trigger.current?.focus();
  }

  function selectList(id: string) {
    closeChoices();
    onSelectList(id);
  }

  return (
    <div
      className={tabs.length ? styles.switcher : styles.emptySwitcher}
      onBlur={event => {
        if (!event.currentTarget.contains(event.relatedTarget)) {
          setIsOpen(false);
        }
      }}
      onKeyDown={event => {
        if (!isOpen || event.key !== 'Escape') return;
        event.preventDefault();
        closeChoices();
      }}
    >
      <h1 aria-label={label} className={styles.title}>
        {!tabs.length && <span className={styles.emptyTitle}>{label}</span>}
        <button
          ref={trigger}
          aria-controls={choicesId}
          aria-expanded={isOpen}
          aria-label={`Switch shopping list: ${label}`}
          className={styles.trigger}
          type="button"
          onClick={() => setIsOpen(open => !open)}
        >
          <span className={styles.highlight}>{label}</span>
          <span aria-hidden="true" className={styles.chevron} />
        </button>
      </h1>
      <nav
        aria-label="List choices"
        className={styles.choices}
        hidden={!isOpen}
        id={choicesId}
      >
        <ListChoices onSelect={selectList} tabs={tabs} />
        <button
          aria-label="Create shopping list"
          className={styles.mobileCreate}
          disabled={isSavingName}
          type="button"
          onClick={() => {
            closeChoices();
            onCreateList();
          }}
        >
          <span aria-hidden="true">+</span> New list
        </button>
      </nav>
    </div>
  );
}
