import { useEffect, useRef, useState, type SubmitEvent } from 'react';

import {
  defaultShoppingListAppearance,
  shoppingListColors,
  shoppingListIcons,
  type ShoppingListAppearance,
} from '@/lib/shopping-list-contracts';

import { ShoppingIcon } from './shopping-icon';

import styles from './shopping.module.css';

export type ListNameDialogProps = Readonly<{
  appearance?: ShoppingListAppearance;
  error?: string;
  isSaving: boolean;
  kind: 'create' | 'rename';
  name: string;
  onCancel: () => void;
  onChangeName: (name: string) => void;
  onConfirm: (name: string, appearance: ShoppingListAppearance) => void;
}>;

export function ListNameDialog({
  appearance,
  error,
  isSaving,
  kind,
  name,
  onCancel,
  onChangeName,
  onConfirm,
}: ListNameDialogProps) {
  const [draft, setDraft] = useState(
    appearance ?? defaultShoppingListAppearance,
  );
  const dialogRef = useRef<HTMLDialogElement>(null);
  const trimmedName = name.trim();
  const isCreating = kind === 'create';
  const pendingLabel = isCreating ? 'Creating list…' : 'Saving list…';
  const submitLabel = isCreating ? 'Create list' : 'Save';

  useEffect(() => {
    const dialog = dialogRef.current;
    const trigger = document.activeElement;
    dialog?.showModal();
    return () => {
      dialog?.close();
      if (trigger instanceof HTMLElement && trigger.isConnected) {
        trigger.focus();
      }
    };
  }, []);

  function submitName(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    if (trimmedName && !isSaving) onConfirm(trimmedName, draft);
  }

  function cancelFromKeyboard(event: React.SyntheticEvent<HTMLDialogElement>) {
    event.preventDefault();
    if (!isSaving) onCancel();
  }

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby="shopping-list-name-title"
      className={styles.dialog}
      onCancel={cancelFromKeyboard}
    >
      <form className={styles.nameForm} onSubmit={submitName}>
        <header className={styles.dialogHeader}>
          <h2 id="shopping-list-name-title">
            {isCreating ? 'New list' : 'List details'}
          </h2>
          <button
            aria-label="Close"
            className={styles.iconButton}
            disabled={isSaving}
            type="button"
            onClick={onCancel}
          >
            <span aria-hidden="true">×</span>
          </button>
        </header>
        <label className={styles.nameField}>
          <span>List name</span>
          <input
            aria-describedby={error ? 'shopping-list-name-error' : undefined}
            aria-invalid={Boolean(error)}
            autoFocus
            placeholder={isCreating ? 'e.g. Weekend shop' : undefined}
            readOnly={isSaving}
            required
            value={name}
            onChange={event => onChangeName(event.target.value)}
          />
        </label>
        <fieldset className={styles.appearanceOptions} disabled={isSaving}>
          <legend>Icon</legend>
          {shoppingListIcons.map(icon => (
            <label key={icon} title={icon}>
              <input
                aria-label={icon}
                checked={draft.icon === icon}
                name="icon"
                type="radio"
                onChange={() => setDraft({ ...draft, icon })}
              />
              <span>
                <ShoppingIcon kind={icon} />
              </span>
            </label>
          ))}
        </fieldset>
        <fieldset className={styles.appearanceOptions} disabled={isSaving}>
          <legend>Color</legend>
          {shoppingListColors.map(color => (
            <label key={color} title={color}>
              <input
                aria-label={color}
                checked={draft.color === color}
                name="color"
                type="radio"
                onChange={() => setDraft({ ...draft, color })}
              />
              <span>
                <i className={styles.colorSwatch} data-color={color} />
              </span>
            </label>
          ))}
        </fieldset>
        {error ? (
          <p
            className={styles.error}
            id="shopping-list-name-error"
            role="alert"
          >
            {error}
          </p>
        ) : null}
        <output className="sr-only">{isSaving ? pendingLabel : ''}</output>
        <div className={styles.dialogActions} data-editing={!isCreating}>
          {isCreating ? (
            <button
              className={styles.plainButton}
              disabled={isSaving}
              type="button"
              onClick={onCancel}
            >
              Cancel
            </button>
          ) : null}
          <button
            className={styles.primaryButton}
            disabled={!trimmedName || isSaving}
            type="submit"
          >
            {isSaving ? pendingLabel : submitLabel}
          </button>
        </div>
      </form>
    </dialog>
  );
}
