import { pageMetadata } from '@/lib/seo';

import { loadForShopper } from '../load-for-shopper';
import ChartCard from './components/chart-card';
import DataTable from './components/data-table';
import EvolutionPageHeader from './components/page-header';
import SummaryCards from './components/summary-cards';
import TitleRow from './components/title-row';

export const metadata = pageMetadata({
  canonicalPath: '/evolution',
  noIndex: true,
  title: 'Evolution',
});

export default async function EvolutionPage() {
  await loadForShopper('/evolution', shopping =>
    shopping.getShoppingListSummaries(),
  );

  return (
    <>
      <EvolutionPageHeader />
      <div className="p-container-margin">
        <TitleRow />
        <div className="grid grid-cols-1 lg:grid-cols-3 gap-gutter mb-stack-lg">
          <ChartCard />
          <SummaryCards />
        </div>
        <DataTable />
      </div>
    </>
  );
}
