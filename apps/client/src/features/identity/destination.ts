import { stringParam, type SearchParamSource } from '@/lib/search-params';

const destinationParams = {
  '/administration': '',
  '/evolution': '',
  '/markets': 'query',
  '/shopping': 'listId',
} as const;

const defaultDestination = '/markets';

export function appDestination(
  pathname: string,
  searchParams: SearchParamSource,
): string | undefined {
  if (!Object.hasOwn(destinationParams, pathname)) return undefined;

  const key = destinationParams[pathname as keyof typeof destinationParams];
  if (
    !key ||
    (searchParams instanceof URLSearchParams &&
      searchParams.getAll(key).length > 1)
  ) {
    return pathname;
  }

  const value = stringParam(searchParams, key);
  return value
    ? `${pathname}?${new URLSearchParams({ [key]: value })}`
    : pathname;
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
