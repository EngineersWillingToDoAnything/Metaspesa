import { readBrowserSignIn } from './browser-sign-in';
import { appDestination, authHref } from './destination';

const unauthorized = 401;
const confirmationTimeoutMs = 3_000;

type Fetcher = (input: string, init: RequestInit) => Promise<Response>;
export type BrowserSessionResume = {
  destination: string;
  pathname: string;
  signal: AbortSignal;
};

const pendingResumes = new Set<BrowserSessionResume>();
let redirectingFrom: string | undefined;

export async function withBrowserSessionResume<T>(
  destination: string,
  signal: AbortSignal,
  request: (resume: BrowserSessionResume) => Promise<T>,
): Promise<T> {
  const resume = { destination, pathname: window.location.pathname, signal };
  pendingResumes.add(resume);
  try {
    return await request(resume);
  } finally {
    pendingResumes.delete(resume);
  }
}

export async function fetchWithSessionRecovery(
  fetcher: Fetcher,
  baseUrl: string,
  path: string,
  init: RequestInit,
  resume?: BrowserSessionResume,
): Promise<Response> {
  const url = `${baseUrl}${path}`;
  if (typeof window === 'undefined') return fetcher(url, init);

  const requestUrl = new URL(window.location.href);
  const { pathname, searchParams } = requestUrl;

  function destinationOnCurrentPage() {
    if (window.location.pathname !== pathname || redirectingFrom === pathname) {
      return undefined;
    }
    if (resume) {
      return resume.pathname === pathname && !resume.signal.aborted
        ? resume.destination
        : undefined;
    }
    const destinations = new Set(
      [...pendingResumes]
        .filter(
          pending => pending.pathname === pathname && !pending.signal.aborted,
        )
        .map(pending => pending.destination),
    );
    if (destinations.size === 1) {
      const [destination] = destinations;
      return destination;
    }
    return window.location.href === requestUrl.href
      ? appDestination(pathname, searchParams)
      : undefined;
  }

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
    // Keep a second confirmed request from replacing this sign-in navigation.
    redirectingFrom = pathname;
    window.location.replace(authHref('/auth/login', destination));
  }
  return response;
}
