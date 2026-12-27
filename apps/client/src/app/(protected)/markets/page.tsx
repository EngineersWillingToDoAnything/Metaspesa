import CatalogueSearch from '@/features/catalogue/catalogue-search';
import ProductGrid from '@/features/catalogue/product-grid';
import { appDestination } from '@/features/identity/destination';
import ShopperAccessDenied from '@/features/identity/shopper-access-denied';
import type { Metadata } from 'next';

import type { PageSearchParams } from '@/lib/search-params';
import { pageMetadata } from '@/lib/seo';
import { loadShoppingListSummaries } from '@/lib/server/shopping-list-summaries';

import { loadForShopper } from '../load-for-shopper';

import styles from '@/features/catalogue/catalogue.module.css';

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
  const load = await loadForShopper(destination, loadShoppingListSummaries);
  if (load.status === 'forbidden') {
    return <ShopperAccessDenied destination={destination} />;
  }

  return (
    <div className={styles.catalogue}>
      <ProductGrid
        header={<CatalogueSearch />}
        shoppingListSummaries={load.data}
      />
    </div>
  );
}
