import { appDestination } from '@/features/identity/destination';
import ShopperAccessDenied from '@/features/identity/shopper-access-denied';
import ShoppingLists from '@/features/shopping/shopping-lists';
import type { Metadata } from 'next';

import { stringParam, type PageSearchParams } from '@/lib/search-params';
import { pageMetadata } from '@/lib/seo';
import { loadShoppingListSummaries } from '@/lib/server/shopping-list-summaries';
import { shoppingListIdParam } from '@/lib/shopping-list/selection';

import { loadForShopper } from '../load-for-shopper';
import { loadShoppingPage } from './shopping-page-loader';

export const metadata: Metadata = pageMetadata({
  canonicalPath: '/shopping',
  noIndex: true,
  title: 'Lista de compra',
});

export default async function ShoppingPage({
  searchParams,
}: Readonly<{ searchParams: Promise<PageSearchParams> }>) {
  const params = await searchParams;
  const selectedListId = shoppingListIdParam(params);
  const checkout = stringParam(params, 'checkout') === '1';
  const destination = appDestination('/shopping', params) ?? '/shopping';
  const load = await loadForShopper(destination, shopping =>
    loadShoppingPage(
      {
        getShoppingList: id => shopping.getShoppingList(id),
        getShoppingListSummaries: loadShoppingListSummaries,
      },
      selectedListId,
    ),
  );
  if (load.status === 'forbidden') {
    return <ShopperAccessDenied destination={destination} />;
  }
  const pageData = load.data;

  return (
    <ShoppingLists
      key={
        selectedListId === undefined
          ? '/shopping'
          : `list:${selectedListId}:${checkout}`
      }
      initialCheckout={checkout}
      initialSelectedListId={pageData.selectedListId}
      initialShoppingList={pageData.shoppingList}
      initialShoppingListSummaries={pageData.shoppingListSummaries}
    />
  );
}
