'use client';

import { appDestination } from '@/features/identity/destination';
import { useSearchParams } from 'next/navigation';
import { useEffect, useRef } from 'react';

import styles from './catalogue.module.css';

const searchDelayMs = 350;

export default function CatalogueSearch() {
  const query = useSearchParams().get('query') ?? '';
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

  function scheduleSearch(value: string) {
    globalThis.clearTimeout(timer.current);
    const nextQuery = value.trim();
    const currentUrl = globalThis.location.href;
    const destination = appDestination('/markets', { query: nextQuery });

    if (destination && nextQuery !== appliedQuery.current) {
      timer.current = globalThis.setTimeout(() => {
        if (globalThis.location.href === currentUrl) {
          appliedQuery.current = nextQuery;
          globalThis.history.pushState(null, '', destination);
        }
      }, searchDelayMs);
    }
  }

  return (
    <header className={styles.header}>
      <h1>Catalogue</h1>
      <search className={styles.search}>
        <span className={styles.searchIcon} aria-hidden="true" />
        <input
          ref={inputRef}
          aria-label="Search products"
          defaultValue={query}
          name="query"
          placeholder="Search products..."
          type="search"
          onChange={event => {
            if (!isComposing.current) scheduleSearch(event.currentTarget.value);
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
      </search>
    </header>
  );
}
