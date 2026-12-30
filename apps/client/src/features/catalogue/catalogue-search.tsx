'use client';

import { appDestination } from '@/features/identity/destination';
import { useSearchParams } from 'next/navigation';
import { useEffect, useRef, useState } from 'react';

import RestMarketApiService from '@/infrastructure/rest-market-api-service';
import { catalogueFilters } from '@/lib/catalogue-search-params';
import type { MarketSummaryMessage } from '@/lib/market-contracts';

import styles from './catalogue.module.css';

const searchDelayMs = 350;

export default function CatalogueSearch() {
  const { market, query } = catalogueFilters(useSearchParams());
  const [markets, setMarkets] = useState<MarketSummaryMessage[]>();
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

  useEffect(() => {
    function restoreSearch() {
      globalThis.clearTimeout(timer.current);
      isComposing.current = false;
      const { query: restored } = catalogueFilters(
        new URLSearchParams(globalThis.location.search),
      );
      appliedQuery.current = restored;
      if (inputRef.current) inputRef.current.value = restored;
    }

    globalThis.addEventListener('popstate', restoreSearch);
    return () => {
      globalThis.clearTimeout(timer.current);
      globalThis.removeEventListener('popstate', restoreSearch);
    };
  }, []);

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

  useEffect(() => {
    if (!market || !markets || markets.some(item => item.id === market)) return;
    const url = new URL(globalThis.location.href);
    if (catalogueFilters(url.searchParams).market === market) {
      url.searchParams.delete('market');
      globalThis.history.replaceState(null, '', url);
    }
  }, [market, markets]);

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
            catalogueFilters(new URL(currentUrl).searchParams).market,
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
            {market && !markets?.some(item => item.id === market) ? (
              <option value={market} disabled>
                Selected market
              </option>
            ) : null}
            {markets?.map(item => (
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
