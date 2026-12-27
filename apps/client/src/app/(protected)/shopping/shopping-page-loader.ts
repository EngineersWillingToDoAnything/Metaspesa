import RestShoppingApiService, {
  ShoppingApiError,
} from '@/infrastructure/rest-shopping-api-service';
import {
  ShoppingListMessage,
  ShoppingListSummaryMessage,
} from '@/lib/shopping-list-contracts';
import { defaultShoppingListId } from '@/lib/shopping-list/selection';

export type ShoppingPageData = {
  selectedListId?: string;
  shoppingList: ShoppingListMessage;
  shoppingListSummaries: ShoppingListSummaryMessage[];
};

const emptyShoppingList: ShoppingListMessage = { products: [] };
const unavailableListStatus = { forbidden: 403, gone: 410, notFound: 404 };
const unavailableListStatuses = new Set(Object.values(unavailableListStatus));

export async function loadShoppingPage(
  service: Pick<
    RestShoppingApiService,
    'getShoppingList' | 'getShoppingListSummaries'
  >,
  requestedListId?: string,
): Promise<ShoppingPageData> {
  const shoppingListSummaries = await service.getShoppingListSummaries();
  const selectedListId =
    requestedListId === undefined
      ? defaultShoppingListId(shoppingListSummaries)
      : shoppingListSummaries.find(summary => summary.id === requestedListId)
          ?.id;

  if (!selectedListId) {
    return {
      selectedListId: undefined,
      shoppingList: emptyShoppingList,
      shoppingListSummaries,
    };
  }

  try {
    return {
      selectedListId,
      shoppingList: await service.getShoppingList(selectedListId),
      shoppingListSummaries,
    };
  } catch (error) {
    if (
      requestedListId === undefined ||
      !(error instanceof ShoppingApiError) ||
      !unavailableListStatuses.has(error.status)
    ) {
      throw error;
    }

    return {
      selectedListId: undefined,
      shoppingList: emptyShoppingList,
      shoppingListSummaries: shoppingListSummaries.filter(
        summary => summary.id !== selectedListId,
      ),
    };
  }
}
