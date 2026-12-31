import { catalogueFilters } from '@/lib/catalogue-search-params';
import { singleStringParam, type SearchParamSource } from '@/lib/search-params';

const destinationParams = {
  '/administration': '',
  '/markets': '',
  '/shopping': 'listId',
} as const;

const defaultDestination = '/markets';

export function appDestination(
  pathname: string,
  searchParams: SearchParamSource,
): string | undefined {
  if (!Object.hasOwn(destinationParams, pathname)) return undefined;

  const params = new URLSearchParams();
  if (pathname === '/markets') {
    const { market, query } = catalogueFilters(searchParams);
    if (query) params.set('query', query);
    if (market) params.set('market', market);
  } else {
    const key = destinationParams[pathname as keyof typeof destinationParams];
    const value = key && singleStringParam(searchParams, key);
    if (value) params.set(key, value);
  }
  return params.size ? `${pathname}?${params}` : pathname;
}

export function resumeDestination(next: string | undefined): string {
  if (!next) return defaultDestination;

  const [pathAndQuery] = next.split('#', 1);
  const [pathname, ...query] = pathAndQuery.split('?');
  const params = new URLSearchParams(query.join('?'));
  return appDestination(pathname, params) ?? defaultDestination;
}

export function authHref(
  path: '/auth/login' | '/auth/register',
  next?: string,
): string {
  return next
    ? `${path}?${new URLSearchParams({ next: resumeDestination(next) })}`
    : path;
}
