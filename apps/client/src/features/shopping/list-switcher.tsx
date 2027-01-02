import { useEffect, useId, useRef, useState, type MouseEvent } from 'react';

import type { ShoppingListTabViewModel } from '@/lib/shopping-list';
import { shoppingListHref } from '@/lib/shopping-list/selection';

import { useRailListSummaries } from './rail-list-summaries';
import { ShoppingIcon } from './shopping-icon';

import styles from './shopping.module.css';

function ListChoice({
  asButton,
  onSelect,
  tab,
}: Readonly<{
  asButton?: boolean;
  onSelect: (id: string) => void;
  tab: ShoppingListTabViewModel;
}>) {
  const { active, id, label, reference } = tab;
  const descriptionId = useId();
  if (!id) return null;
  const accessibleName = reference ? `${label}, reference ${reference}` : label;
  const description = `${tab.ownershipLabel} · ${tab.itemCountLabel}`;
  const content = (
    <>
      <span
        className={styles.listStamp}
        data-color={tab.color}
        data-icon={tab.icon}
      >
        <ShoppingIcon kind={tab.icon} />
      </span>
      <span className={styles.choiceText}>
        <span>
          {label}
          {reference ? (
            <small className={styles.listReference}>#{reference}</small>
          ) : null}
        </span>
        <small className={styles.choiceMeta}>{tab.ownershipLabel}</small>
      </span>
      <span className={styles.choiceCount}>{tab.itemCount}</span>
    </>
  );

  function followList(event: MouseEvent<HTMLAnchorElement>, listId: string) {
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) {
      return;
    }
    event.preventDefault();
    onSelect(listId);
  }

  return (
    <li>
      {asButton ? (
        <button
          aria-current={active ? 'true' : undefined}
          aria-label={accessibleName}
          aria-describedby={descriptionId}
          className={styles.choice}
          type="button"
          onClick={() => onSelect(id)}
        >
          {content}
        </button>
      ) : (
        <a
          aria-current={active ? 'page' : undefined}
          aria-label={accessibleName}
          aria-describedby={descriptionId}
          className={styles.choice}
          href={shoppingListHref(id)}
          onClick={event => followList(event, id)}
        >
          {content}
        </a>
      )}
      <span className="sr-only" id={descriptionId}>
        {description}
      </span>
    </li>
  );
}

export function ListChoices({
  asButtons,
  onSelect,
  tabs,
}: Readonly<{
  asButtons?: boolean;
  onSelect: (id: string) => void;
  tabs: ShoppingListTabViewModel[];
}>) {
  if (!tabs.length) return null;
  return (
    <ul className={styles.listChoices}>
      {tabs.map(tab => (
        <ListChoice
          key={tab.id}
          asButton={asButtons}
          onSelect={onSelect}
          tab={tab}
        />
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
  variant = 'shopping',
}: Readonly<{
  isSavingName?: boolean;
  label: string;
  onCreateList?: () => void;
  onSelectList: (id: string) => void;
  tabs: ShoppingListTabViewModel[];
  variant?: 'catalogue' | 'shopping';
}>) {
  const choicesId = useId();
  const switcher = useRef<HTMLDivElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const [isOpen, setIsOpen] = useState(false);
  const isCatalogue = variant === 'catalogue';
  const active = tabs.find(tab => tab.active);
  const refresh = useRailListSummaries()?.refresh;

  function closeChoices() {
    setIsOpen(false);
    trigger.current?.focus();
  }

  useEffect(() => {
    if (!isOpen) return;

    function dismissOutside(event: Event) {
      if (
        event.target instanceof Node &&
        !switcher.current?.contains(event.target)
      ) {
        setIsOpen(false);
      }
    }

    function dismissOnEscape(event: KeyboardEvent) {
      if (event.key !== 'Escape' || event.defaultPrevented) return;
      event.preventDefault();
      closeChoices();
    }

    document.addEventListener('focusin', dismissOutside);
    document.addEventListener('pointerdown', dismissOutside);
    document.addEventListener('keydown', dismissOnEscape);
    return () => {
      document.removeEventListener('focusin', dismissOutside);
      document.removeEventListener('pointerdown', dismissOutside);
      document.removeEventListener('keydown', dismissOnEscape);
    };
  }, [isOpen]);

  function selectList(id: string) {
    closeChoices();
    onSelectList(id);
  }

  const triggerButton = (
    <button
      ref={trigger}
      aria-controls={choicesId}
      aria-expanded={isOpen}
      aria-label={`Switch shopping list: ${label}`}
      className={
        isCatalogue ? styles.trigger : `${styles.trigger} ${styles.listTrigger}`
      }
      type="button"
      onClick={() => {
        if (!isOpen) void refresh?.();
        setIsOpen(!isOpen);
      }}
    >
      {active ? (
        <span
          className={styles.listStamp}
          data-color={active.color}
          data-icon={active.icon}
        >
          <ShoppingIcon kind={active.icon} />
        </span>
      ) : null}
      <span
        className={isCatalogue ? styles.catalogueListName : styles.highlight}
      >
        {label}
        {active?.reference ? (
          <small className={styles.listReference}>#{active.reference}</small>
        ) : null}
      </span>
      <span aria-hidden="true" className={styles.chevron} />
    </button>
  );
  const switcherClass = tabs.length ? styles.switcher : styles.emptySwitcher;
  const Choices = isCatalogue ? 'fieldset' : 'nav';

  return (
    <div
      ref={switcher}
      className={
        isCatalogue
          ? `${switcherClass} ${styles.catalogueSwitcher}`
          : switcherClass
      }
    >
      {isCatalogue ? (
        triggerButton
      ) : (
        <h1 aria-label={label} className={styles.title}>
          {!tabs.length && <span className={styles.emptyTitle}>{label}</span>}
          {triggerButton}
        </h1>
      )}
      <Choices
        aria-label="List choices"
        className={styles.choices}
        hidden={!isOpen}
        id={choicesId}
      >
        <ListChoices
          asButtons={isCatalogue}
          onSelect={selectList}
          tabs={tabs}
        />
        {onCreateList ? (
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
        ) : null}
      </Choices>
    </div>
  );
}
