'use client';

import { appDestination } from '@/features/identity/destination';
import { useSearchParams } from 'next/navigation';
import type { SubmitEvent } from 'react';

import styles from './catalogue.module.css';

function submitSearch(event: SubmitEvent<HTMLFormElement>) {
  event.preventDefault();
  const value = new FormData(event.currentTarget).get('query');
  const destination = appDestination('/markets', {
    query: typeof value === 'string' ? value.trim() : '',
  });
  if (
    destination &&
    destination !== globalThis.location.pathname + globalThis.location.search
  ) {
    globalThis.history.pushState(null, '', destination);
  }
}

export default function CatalogueSearch() {
  const query = useSearchParams().get('query') ?? '';

  return (
    <header className={styles.header}>
      <h1>Catalogue</h1>
      <search>
        <form
          action="/markets"
          className={styles.search}
          onSubmit={submitSearch}
        >
          <span className={styles.searchIcon} aria-hidden="true" />
          <input
            key={query}
            aria-label="Search products"
            defaultValue={query}
            name="query"
            placeholder="Search products..."
            type="search"
          />
          <button type="submit">Search</button>
        </form>
      </search>
    </header>
  );
}
