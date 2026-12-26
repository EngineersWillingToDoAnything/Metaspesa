import { appDestination, authHref } from './destination';

const unauthorized = 401;

type Fetcher = (input: string, init: RequestInit) => Promise<Response>;

export async function fetchWithSessionRecovery(
  fetcher: Fetcher,
  baseUrl: string,
  path: string,
  init: RequestInit,
): Promise<Response> {
  const requestUrl =
    typeof window === 'undefined' ? undefined : window.location.href;
  const response = await fetcher(`${baseUrl}${path}`, init);
  if (
    response.status !== unauthorized ||
    !requestUrl ||
    window.location.href !== requestUrl
  ) {
    return response;
  }

  const { pathname, searchParams } = new URL(requestUrl);
  const destination = appDestination(pathname, searchParams);
  if (!destination) return response;

  const currentSession = await fetcher(`${baseUrl}/shopping-lists`, {
    cache: 'no-store',
    credentials: 'include',
  }).catch(() => undefined);
  if (
    currentSession?.status === unauthorized &&
    window.location.href === requestUrl
  ) {
    window.location.replace(authHref('/auth/login', destination));
  }
  return response;
}
