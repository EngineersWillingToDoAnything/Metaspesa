'use client';

import {
  appDestination,
  catalogueMarket,
} from '@/features/identity/destination';
import { useSearchParams } from 'next/navigation';
import { useEffect, useRef, useState } from 'react';

import RestMarketApiService from '@/infrastructure/rest-market-api-service';
import type { MarketSummaryMessage } from '@/lib/market-contracts';

import styles from './catalogue.module.css';

const searchDelayMs = 350;

export default function CatalogueSearch() {
  const params = useSearchParams();
  const query = params.get('query') ?? '';
  const market = catalogueMarket(params);
  const [markets, setMarkets] = useState<MarketSummaryMessage[]>([]);
  const [marketLoadFailed, setMarketLoadFailed] = useState(false);
  const [marketAttempt, setMarketAttempt] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);
  const appliedQuery = useRef(query);
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  const isComposing = useRef(false);

  useEffect(() => {
    if (appliedQuery.current !== query) {
      globalThis.clearTimeout(timer.current);
      appliedQuery.current = query;
      if (inputRef.current) inputRef.current.value = query;
    }
  }, [query]);

  useEffect(() => () => globalThis.clearTimeout(timer.current), []);

  useEffect(() => {
    const request = new AbortController();
    new RestMarketApiService().getMarkets({ signal: request.signal }).then(
      items => {
        if (!request.signal.aborted) setMarkets(items);
      },
      () => {
        if (!request.signal.aborted) setMarketLoadFailed(true);
      },
    );
    return () => request.abort();
  }, [marketAttempt]);

  function applyFilters(nextQuery: string, nextMarket: string | undefined) {
    const destination = appDestination('/markets', {
      market: nextMarket,
      query: nextQuery,
    });
    if (
      destination &&
      destination !== globalThis.location.pathname + globalThis.location.search
    ) {
      appliedQuery.current = nextQuery;
      globalThis.history.pushState(null, '', destination);
    }
  }

  function scheduleSearch(value: string) {
    globalThis.clearTimeout(timer.current);
    const nextQuery = value.trim();
    const currentUrl = globalThis.location.href;
    if (nextQuery !== appliedQuery.current) {
      timer.current = globalThis.setTimeout(() => {
        if (globalThis.location.href === currentUrl) {
          applyFilters(
            nextQuery,
            catalogueMarket(new URL(currentUrl).searchParams),
          );
        }
      }, searchDelayMs);
    }
  }

  return (
    <header className={styles.header}>
      <h1>Catalogue</h1>
      <search className={styles.catalogueTools}>
        <div className={styles.search}>
          <span className={styles.searchIcon} aria-hidden="true" />
          <input
            ref={inputRef}
            aria-label="Search products or brands"
            defaultValue={query}
            name="query"
            placeholder="Search products or brands"
            type="search"
            onChange={event => {
              if (!isComposing.current) {
                scheduleSearch(event.currentTarget.value);
              }
            }}
            onCompositionEnd={event => {
              isComposing.current = false;
              scheduleSearch(event.currentTarget.value);
            }}
            onCompositionStart={() => {
              isComposing.current = true;
              globalThis.clearTimeout(timer.current);
            }}
          />
        </div>
        <label className={styles.marketFilter}>
          <span>Market</span>
          <select
            value={market ?? ''}
            onChange={event => {
              globalThis.clearTimeout(timer.current);
              const nextQuery = isComposing.current
                ? appliedQuery.current
                : (inputRef.current?.value ?? '').trim();
              applyFilters(nextQuery, event.currentTarget.value || undefined);
            }}
          >
            <option value="">All markets</option>
            {market && !markets.some(item => item.id === market) ? (
              <option value={market} disabled>
                Selected market
              </option>
            ) : null}
            {markets.map(item => (
              <option key={item.id} value={item.id}>
                {item.name}
              </option>
            ))}
          </select>
        </label>
        {marketLoadFailed ? (
          <button
            className={styles.marketRetry}
            type="button"
            onClick={() => {
              setMarketLoadFailed(false);
              setMarketAttempt(attempt => attempt + 1);
            }}
          >
            Retry loading markets
          </button>
        ) : null}
      </search>
    </header>
  );
}
