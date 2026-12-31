const signInKey = 'metaspesa:sign-in';

export function readBrowserSignIn(): string | null {
  try {
    return window.localStorage.getItem(signInKey);
  } catch {
    return null;
  }
}

export function recordBrowserSignIn(): void {
  try {
    window.localStorage.setItem(signInKey, crypto.randomUUID());
  } catch {
    // Sign-in also works when browser storage is unavailable.
  }
}

export function clearBrowserSignIn(): void {
  try {
    window.localStorage.removeItem(signInKey);
  } catch {
    // The session cookie is cleared even when browser storage is unavailable.
  }
}
