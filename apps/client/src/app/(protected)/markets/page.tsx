import { appDestination } from '@/features/identity/destination';
import ShopperAccessDenied from '@/features/identity/shopper-access-denied';
import type { Metadata } from 'next';

import type { PageSearchParams } from '@/lib/search-params';
import { pageMetadata } from '@/lib/seo';

import { loadForShopper } from '../load-for-shopper';
import FilterHeader from './components/filter-header';
import ProductGrid from './components/product-grid';

export const metadata: Metadata = pageMetadata({
  canonicalPath: '/markets',
  noIndex: true,
  title: 'Catalogue',
});

export default async function MarketsPage({
  searchParams,
}: Readonly<{ searchParams: Promise<PageSearchParams> }>) {
  const destination =
    appDestination('/markets', await searchParams) ?? '/markets';
  const load = await loadForShopper(destination, shopping =>
    shopping.getShoppingListSummaries(),
  );
  if (load.status === 'forbidden') {
    return <ShopperAccessDenied destination={destination} />;
  }

  return (
    <>
      <FilterHeader />
      <ProductGrid shoppingListSummaries={load.data} />
    </>
  );
}
