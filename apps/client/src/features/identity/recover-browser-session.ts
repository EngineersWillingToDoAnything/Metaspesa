import { appDestination, authHref } from './destination';

const unauthorized = 401;

export function recoverBrowserSession(response: Response): void {
  if (response.status !== unauthorized || typeof window === 'undefined') return;

  const { pathname, search } = window.location;
  const destination = appDestination(pathname, new URLSearchParams(search));
  if (destination) {
    window.location.replace(authHref('/auth/login', destination));
  }
}
