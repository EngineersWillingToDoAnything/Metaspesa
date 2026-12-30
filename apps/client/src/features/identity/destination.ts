import { stringParam, type SearchParamSource } from '@/lib/search-params';

const destinationParams = {
  '/administration': '',
  '/markets': 'query',
  '/shopping': 'listId',
} as const;

const defaultDestination = '/markets';

export function catalogueMarket(params: SearchParamSource): string | undefined {
  const market = singleParam(params, 'market');
  return market && /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(market)
    ? market.toLowerCase()
    : undefined;
}

function singleParam(params: SearchParamSource, key: string) {
  return params instanceof URLSearchParams && params.getAll(key).length > 1
    ? undefined
    : stringParam(params, key);
}

export function appDestination(
  pathname: string,
  searchParams: SearchParamSource,
): string | undefined {
  if (!Object.hasOwn(destinationParams, pathname)) return undefined;

  const params = new URLSearchParams();
  const key = destinationParams[pathname as keyof typeof destinationParams];
  const value = key && singleParam(searchParams, key);
  if (value) params.set(key, value);
  const market =
    pathname === '/markets' ? catalogueMarket(searchParams) : undefined;
  if (market) params.set('market', market);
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
