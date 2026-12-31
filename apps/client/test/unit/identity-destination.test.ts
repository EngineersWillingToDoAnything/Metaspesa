import {
  appDestination,
  resumeDestination,
} from '@/features/identity/destination';
import { describe, expect, it } from 'vitest';

describe('resuming a Field Notes destination', () => {
  it('resumes the Product name from a legacy Catalogue link', () => {
    expect(
      resumeDestination(
        '/markets?query=milk%20%26%20honey&brand=Old&sort=priceAsc',
      ),
    ).toBe('/markets?query=milk+%26+honey');
  });

  it('drops ambiguous Shopping list IDs in both route representations', () => {
    const duplicated = ['first', 'second'];
    expect(appDestination('/shopping', { listId: duplicated })).toBe(
      '/shopping',
    );
    expect(resumeDestination('/shopping?listId=first&listId=second')).toBe(
      '/shopping',
    );
  });

  it('resumes a trimmed search and discards an empty Market ID', () => {
    expect(
      resumeDestination(
        '/markets?query=+milk+&market=00000000-0000-0000-0000-000000000000',
      ),
    ).toBe('/markets?query=milk');
  });

  it.each(['//example.com/shopping', '/auth/login', '/shopping/../markets'])(
    'falls back to Catalogue for %s',
    destination => {
      expect(resumeDestination(destination)).toBe('/markets');
    },
  );
});
