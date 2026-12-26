import { ShoppingApiError } from '@/infrastructure/rest-shopping-api-service';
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

const forbiddenStatus = 403;
const serverErrorStatus = 500;

export default async function EvolutionPage() {
  const access = await loadForShopper('/evolution', async shopping => {
    try {
      await shopping.checkShopperSession();
      return 'allowed';
    } catch (error) {
      if (
        error instanceof ShoppingApiError &&
        error.status === forbiddenStatus
      ) {
        return 'forbidden';
      }
      if (
        error instanceof TypeError ||
        (error instanceof ShoppingApiError && error.status >= serverErrorStatus)
      ) {
        return 'unavailable';
      }
      throw error;
    }
  });

  if (access === 'forbidden') {
    return (
      <div className="p-container-margin">
        <h1 className="font-headline-lg text-headline-lg">Access denied</h1>
        <p>Your account cannot open Evolution.</p>
      </div>
    );
  }

  if (access === 'unavailable') {
    return (
      <div className="space-y-stack-sm p-container-margin">
        <h1 className="font-headline-lg text-headline-lg">
          Evolution unavailable
        </h1>
        <p>We couldn’t verify your session. Try again in a moment.</p>
        <form action="/evolution">
          <button
            className="rounded-lg bg-primary px-4 py-2 text-on-primary"
            type="submit"
          >
            Try again
          </button>
        </form>
      </div>
    );
  }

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
