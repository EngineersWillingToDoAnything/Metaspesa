import { readBrowserSignIn } from './browser-sign-in';
import { appDestination, authHref } from './destination';

const unauthorized = 401;
const confirmationTimeoutMs = 3_000;

type Fetcher = (input: string, init: RequestInit) => Promise<Response>;
const pendingResumes = new Map<string, { destination: string }>();

export async function fetchWithSessionRecovery(
  fetcher: Fetcher,
  baseUrl: string,
  path: string,
  init: RequestInit,
  resumeAt?: string,
): Promise<Response> {
  const url = `${baseUrl}${path}`;
  if (typeof window === 'undefined') return fetcher(url, init);

  const requestUrl = new URL(window.location.href);
  const { pathname, searchParams } = requestUrl;
  const pending = resumeAt ? { destination: resumeAt } : undefined;
  if (pending) pendingResumes.set(pathname, pending);

  let destinationAfterWrite = resumeAt;
  function destinationOnCurrentPage() {
    if (window.location.pathname !== pathname) return undefined;
    destinationAfterWrite =
      pendingResumes.get(pathname)?.destination ?? destinationAfterWrite;
    return (
      destinationAfterWrite ??
      (window.location.href === requestUrl.href
        ? appDestination(pathname, searchParams)
        : undefined)
    );
  }

  try {
    const response = await fetcher(url, init);
    if (response.status !== unauthorized || !destinationOnCurrentPage()) {
      return response;
    }

    const signIn = readBrowserSignIn();
    const currentSession = await fetcher(`${baseUrl}/shopping-lists`, {
      cache: 'no-store',
      credentials: 'include',
      signal: AbortSignal.timeout(confirmationTimeoutMs),
    }).catch(() => undefined);
    const destination = destinationOnCurrentPage();
    if (
      currentSession?.status === unauthorized &&
      destination &&
      readBrowserSignIn() === signIn
    ) {
      window.location.replace(authHref('/auth/login', destination));
    }
    return response;
  } finally {
    if (pending && pendingResumes.get(pathname) === pending) {
      pendingResumes.delete(pathname);
    }
  }
}
