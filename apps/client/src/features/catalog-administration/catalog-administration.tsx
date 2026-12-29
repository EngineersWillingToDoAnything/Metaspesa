'use client';

import { useEffect, useState } from 'react';

import RestMarketApiService from '@/infrastructure/rest-market-api-service';
import type { MarketSummaryMessage } from '@/lib/market-contracts';

import { BrandAdministration } from './brand-registration-form';
import { MarketRegistrationForm } from './market-registration-form';
import { RegistrationPanel } from './registration-panel';

import styles from './catalog-administration.module.css';

type Registry = {
  kind: 'failed' | 'loaded';
  markets: MarketSummaryMessage[];
  revision: number;
};

function MarketAdministration({
  initialMarkets,
}: Readonly<{ initialMarkets: MarketSummaryMessage[] }>) {
  const [revision, setRevision] = useState(0);
  const [registry, setRegistry] = useState<Registry>({
    kind: 'loaded',
    markets: initialMarkets,
    revision,
  });
  const refreshRegistry = () => setRevision(previous => previous + 1);
  const current = registry.revision === revision ? registry : null;

  useEffect(() => {
    if (revision === 0) return;

    const request = new AbortController();
    void new RestMarketApiService()
      .getMarkets({
        cache: 'no-store',
        recoverSession: false,
        signal: request.signal,
      })
      .then(
        markets => {
          if (!request.signal.aborted) {
            setRegistry({ kind: 'loaded', markets, revision });
          }
        },
        () => {
          if (!request.signal.aborted) {
            setRegistry(previous => ({
              ...previous,
              kind: 'failed',
              revision,
            }));
          }
        },
      );
    return () => request.abort();
  }, [revision]);

  return (
    <>
      <RegistrationPanel entity="market" onAttemptFinished={refreshRegistry}>
        <MarketRegistrationForm onRegistered={refreshRegistry} />
      </RegistrationPanel>
      <section aria-labelledby="market-registry" className={styles.sheet}>
        <header className={styles.registryHeading}>
          <h2 id="market-registry">Registered markets</h2>
          {current?.kind === 'loaded' && (
            <strong className={styles.badge}>{current.markets.length}</strong>
          )}
        </header>
        {current?.kind === 'failed' && (
          <div className={styles.importIssue} role="alert">
            <strong>Registry refresh failed</strong>
            <p>The list below is out of date.</p>
            <button
              className={styles.secondary}
              onClick={refreshRegistry}
              type="button"
            >
              Retry registry
            </button>
          </div>
        )}
        <output className={styles.registryStatus}>
          {!current && 'Loading markets…'}
          {current?.kind === 'loaded' && revision > 0 && 'Registry refreshed'}
        </output>
        {current?.kind === 'loaded' && current.markets.length === 0 && (
          <p>No markets registered yet.</p>
        )}
        {registry.markets.length > 0 && (
          <ul className={styles.records}>
            {registry.markets.map(market => (
              <li key={market.id}>
                <div>
                  <strong>{market.name}</strong>
                  {market.logoUrl ? <small>Logo saved</small> : null}
                </div>
              </li>
            ))}
          </ul>
        )}
      </section>
    </>
  );
}

export default function CatalogAdministration({
  initialMarkets,
}: Readonly<{ initialMarkets: MarketSummaryMessage[] }>) {
  const [view, setView] = useState<'Markets' | 'Brands'>('Markets');

  return (
    <>
      <fieldset className={styles.segments} aria-label="Administration view">
        {(['Markets', 'Brands'] as const).map(section => (
          <button
            aria-controls={`administration-${section.toLowerCase()}`}
            aria-pressed={section === view}
            key={section}
            onClick={() => setView(section)}
            type="button"
          >
            {section}
          </button>
        ))}
      </fieldset>
      <div id="administration-markets" hidden={view !== 'Markets'}>
        <div className={styles.panels}>
          <MarketAdministration initialMarkets={initialMarkets} />
        </div>
      </div>
      <div id="administration-brands" hidden={view !== 'Brands'}>
        <div className={styles.panels}>
          <BrandAdministration />
        </div>
      </div>
    </>
  );
}
