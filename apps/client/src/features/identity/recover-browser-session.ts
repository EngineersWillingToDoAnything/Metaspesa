import { readBrowserSignIn } from './browser-sign-in';
import { appDestination, authHref } from './destination';

const unauthorized = 401;
const confirmationTimeoutMs = 3_000;

type Fetcher = (input: string, init: RequestInit) => Promise<Response>;

export async function fetchWithSessionRecovery(
  fetcher: Fetcher,
  baseUrl: string,
  path: string,
  init: RequestInit,
  resumeAt?: string,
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

  const signIn = readBrowserSignIn();
  const currentSession = await fetcher(`${baseUrl}/shopping-lists`, {
    cache: 'no-store',
    credentials: 'include',
    signal: AbortSignal.timeout(confirmationTimeoutMs),
  }).catch(() => undefined);
  if (
    currentSession?.status === unauthorized &&
    window.location.href === requestUrl &&
    readBrowserSignIn() === signIn
  ) {
    window.location.replace(authHref('/auth/login', resumeAt ?? destination));
  }
  return response;
}
