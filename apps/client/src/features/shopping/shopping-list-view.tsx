import { CheckoutReview } from './checkout-review';
import { ListHeader } from './list-header';
import { ListNameDialog } from './list-name-dialog';
import { ListRail } from './list-rail';
import { ShoppingListDetail } from './shopping-list-detail';
import { ShoppingListLoadingState } from './shopping-list-loading-state';
import type { useShoppingListController } from './use-shopping-list-controller';

import styles from './shopping.module.css';

type Props = Readonly<ReturnType<typeof useShoppingListController>>;

function ListContent({
  detailError,
  handleCancelDeleteItem,
  handleConfirmDeleteItem,
  handleOpenCheckout,
  itemPendingDelete,
  handleChangeItemAmount,
  handleRetryLoad,
  handleRequestDeleteItem,
  handleToggleItemChecked,
  isLoading,
  selectedListBusy,
  viewModel,
}: Props) {
  if (isLoading) return <ShoppingListLoadingState />;
  if (detailError) {
    return (
      <div className={styles.notice}>
        <p role="alert">{detailError}</p>
        <button
          className={styles.outlineButton}
          onClick={handleRetryLoad}
          type="button"
        >
          Retry loading list
        </button>
      </div>
    );
  }
  if (!viewModel) return null;

  return (
    <ShoppingListDetail
      isUpdating={selectedListBusy}
      itemPendingDelete={itemPendingDelete}
      onCancelDeleteItem={handleCancelDeleteItem}
      onCheckout={handleOpenCheckout}
      onConfirmDeleteItem={handleConfirmDeleteItem}
      viewModel={viewModel}
      onChangeItemAmount={handleChangeItemAmount}
      onRequestDeleteItem={handleRequestDeleteItem}
      onToggleItemChecked={handleToggleItemChecked}
    />
  );
}

export function ShoppingListView(props: Props) {
  const {
    handleCreateList,
    handleEditListName,
    handleSelectList,
    isSavingName,
    listUnavailable,
    nameEditor,
    selectedListBusy,
    tabs,
    viewModel,
  } = props;
  const selectedLabel = tabs.find(tab => tab.active)?.label;
  const title =
    viewModel?.listName ??
    selectedLabel ??
    (tabs.length ? 'Choose a list' : 'No shopping lists yet');

  return (
    <div className={styles.shopping}>
      <ListRail
        isSavingName={isSavingName}
        tabs={tabs}
        onCreateList={handleCreateList}
        onSelectList={handleSelectList}
      />
      {listUnavailable ? (
        <p className={styles.notice} role="alert">
          This shopping list is unavailable. Choose a list you can access or
          create a new list.
        </p>
      ) : null}
      {props.checkoutOpen && viewModel ? (
        <CheckoutReview
          isSubmitting={selectedListBusy}
          onBack={props.handleCloseCheckout}
          onSubmit={props.handleSubmitCheckout}
          viewModel={viewModel}
        />
      ) : (
        <>
          <ListHeader
            canEdit={Boolean(viewModel)}
            isBusy={selectedListBusy}
            isSavingName={isSavingName}
            label={title}
            tabs={tabs}
            onCreateList={handleCreateList}
            onEditListName={handleEditListName}
            onSelectList={handleSelectList}
          />
          <ListContent {...props} />
        </>
      )}
      {nameEditor ? <ListNameDialog {...nameEditor} /> : null}
    </div>
  );
}
