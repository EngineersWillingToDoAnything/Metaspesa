import type { CredentialsMessage, RegistrationMessage } from './auth-contracts';

export default interface AuthService {
  login(credentials: CredentialsMessage): Promise<void>;
  register(credentials: RegistrationMessage): Promise<void>;
}
