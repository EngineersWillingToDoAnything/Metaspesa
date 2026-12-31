import { fetchWithSessionRecovery } from '@/features/identity/recover-browser-session';

import type {
  CredentialsMessage,
  RegistrationMessage,
  ShopperProfile,
} from '@/lib/auth-contracts';
import AuthService from '@/lib/auth-service';
import { getRestApiUrl } from '@/lib/rest-api-url';

interface ProblemDetails {
  title?: unknown;
}

type Fetcher = (input: string, init: RequestInit) => Promise<Response>;

export default class RestAuthService implements AuthService {
  private readonly baseUrl: string;

  public constructor(
    baseUrl = getRestApiUrl(),
    private readonly fetcher: Fetcher = globalThis.fetch.bind(globalThis),
  ) {
    this.baseUrl = baseUrl.replace(/\/$/, '');
  }

  public async login(credentials: CredentialsMessage): Promise<void> {
    await this.request('/auth/sessions', 'Login failed.', {
      body: JSON.stringify(credentials),
      method: 'POST',
    });
  }

  public async register(credentials: RegistrationMessage): Promise<void> {
    await this.request('/auth/registrations', 'Registration failed.', {
      body: JSON.stringify(credentials),
      method: 'POST',
    });
  }

  public async getProfile(token: string): Promise<ShopperProfile> {
    const response = await this.request(
      '/auth/profile',
      'Could not load your account details.',
      {
        cache: 'no-store',
        headers: { Authorization: `Bearer ${token}` },
      },
    );
    return (await response.json()) as ShopperProfile;
  }

  public async updateDisplayName(displayName: string): Promise<void> {
    await this.request(
      '/auth/profile',
      'Could not save your display name.',
      {
        body: JSON.stringify({ displayName }),
        method: 'PATCH',
      },
      true,
    );
  }

  public async signOut(): Promise<void> {
    await this.request(
      '/auth/sessions/current',
      'Could not sign out. Please try again.',
      {
        method: 'DELETE',
      },
    );
  }

  private async request(
    path: string,
    fallbackMessage: string,
    init: RequestInit,
    recoverSession = false,
  ): Promise<Response> {
    const request: RequestInit = {
      credentials: 'include',
      ...init,
      headers: init.body
        ? { 'Content-Type': 'application/json' }
        : init.headers,
    };
    const response = recoverSession
      ? await fetchWithSessionRecovery(
          this.fetcher,
          this.baseUrl,
          path,
          request,
        )
      : await this.fetcher(`${this.baseUrl}${path}`, request);
    if (response.ok) {
      return response;
    }

    let message = fallbackMessage;
    try {
      const problem = (await response.json()) as ProblemDetails;
      if (typeof problem.title === 'string' && problem.title.length > 0) {
        message = problem.title;
      }
    } catch {
      // Malformed error response uses stable fallback.
    }
    throw new Error(message);
  }
}
