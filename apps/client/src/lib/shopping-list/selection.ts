import {
  hasParam,
  stringParam,
  type SearchParamSource,
} from '@/lib/search-params';
import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

export function shoppingListIdParam(
  params: SearchParamSource,
): string | undefined {
  if (!hasParam(params, 'listId')) return undefined;
  if (
    params instanceof URLSearchParams &&
    params.getAll('listId').length !== 1
  ) {
    return '';
  }
  return stringParam(params, 'listId') ?? '';
}

export function defaultShoppingListId(
  summaries: ShoppingListSummaryMessage[],
): string | undefined {
  return summaries.find(summary => summary.isTemporary)?.id ?? summaries[0]?.id;
}

export function shoppingListHref(id: string) {
  return `/shopping?${new URLSearchParams({ listId: id })}`;
}

export function shoppingCheckoutHref(id: string) {
  return `${shoppingListHref(id)}&checkout=1`;
}
