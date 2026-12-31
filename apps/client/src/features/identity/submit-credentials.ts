import RestAuthService from '@/infrastructure/rest-auth-service';
import { Credentials } from '@/lib/auth-domain';
import { getAuthErrorMessage } from '@/lib/auth-errors';

import { recordBrowserSignIn } from './browser-sign-in';

type AuthState = { error?: string; success?: true } | null;

function readCredential(formData: FormData, name: string): string {
  const value = formData.get(name);
  return typeof value === 'string' ? value : '';
}

export async function login(
  _: AuthState,
  formData: FormData,
): Promise<AuthState> {
  const username = readCredential(formData, 'username');
  const password = readCredential(formData, 'password');
  const credentials = new Credentials(username, password);
  if (!credentials.hasValidUsername()) {
    return { error: 'Username cannot be empty.' };
  }

  try {
    await new RestAuthService().login({ password, username });
    recordBrowserSignIn();
    return { success: true };
  } catch (error) {
    return {
      error: getAuthErrorMessage(error, 'Login failed. Please try again.'),
    };
  }
}

export async function register(
  _: AuthState,
  formData: FormData,
): Promise<AuthState> {
  const displayName = readCredential(formData, 'display-name').trim();
  const username = readCredential(formData, 'username');
  const password = readCredential(formData, 'password');
  if (!displayName) {
    return { error: 'Enter your name.' };
  }
  const credentials = new Credentials(username, password);
  if (!credentials.hasValidUsername()) {
    return { error: 'Username cannot be empty.' };
  }
  if (!credentials.hasValidPassword()) {
    return {
      error:
        'Password must be at least 10 characters and include uppercase, lowercase, digit, and special character.',
    };
  }
  if (password !== formData.get('confirm-password')) {
    return { error: 'Passwords do not match.' };
  }

  try {
    await new RestAuthService().register({ displayName, password, username });
    return { success: true };
  } catch (error) {
    return {
      error: getAuthErrorMessage(
        error,
        'Registration failed. Please try again.',
      ),
    };
  }
}
