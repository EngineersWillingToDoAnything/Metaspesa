import CatalogAdministration from '@/features/catalog-administration/catalog-administration';
import { authHref } from '@/features/identity/destination';
import type { Metadata } from 'next';
import Link from 'next/link';
import { redirect } from 'next/navigation';
import { Suspense } from 'react';

import RestMarketApiService, {
  MarketApiError,
} from '@/infrastructure/rest-market-api-service';
import { getAuthToken } from '@/lib/server/auth-cookie';
import { readShopperRole } from '@/lib/server/shopper-role';

import styles from '@/features/catalog-administration/catalog-administration.module.css';

export const metadata: Metadata = {
  robots: { index: false },
  title: 'Administration',
};

const unauthorized = 401;
const forbidden = 403;

export default async function AdministrationPage() {
  const role = await readShopperRole();
  if (!role) redirect(authHref('/auth/login', '/administration'));

  return (
    <div className={styles.page}>
      <header className={styles.heading}>
        <p>Catalogue</p>
        <h1>Administration</h1>
      </header>
      <Suspense
        fallback={<output className={styles.sheet}>Loading markets…</output>}
      >
        <AdministrationContent canAdminister={role === 'CatalogAdmin'} />
      </Suspense>
    </div>
  );
}

async function AdministrationContent({
  canAdminister,
}: Readonly<{ canAdminister: boolean }>) {
  const registry = canAdminister ? await loadRegistry() : 'denied';
  if (Array.isArray(registry)) {
    return <CatalogAdministration initialMarkets={registry} />;
  }

  return (
    <section className={styles.sheet}>
      <p>
        {registry === 'denied'
          ? 'Catalog Admin access is required.'
          : 'Could not load registered markets.'}
      </p>
      {registry === 'failed' ? (
        <form action="/administration">
          <button className={styles.secondary} type="submit">
            Retry registry
          </button>
        </form>
      ) : (
        <Link className={styles.secondary} href="/markets">
          Back to Catalogue
        </Link>
      )}
    </section>
  );
}

async function loadRegistry() {
  const token = await getAuthToken();
  try {
    return await new RestMarketApiService().getMarkets({
      cache: 'no-store',
      token,
    });
  } catch (error) {
    if (error instanceof MarketApiError) {
      if (error.status === unauthorized) {
        redirect(authHref('/auth/login', '/administration'));
      }
      if (error.status === forbidden) return 'denied';
    }
    return 'failed';
  }
}
