export interface CredentialsMessage {
  username: string;
  password: string;
}

export interface RegistrationMessage extends CredentialsMessage {
  displayName: string;
}

export interface ShopperProfile {
  id: string;
  username: string;
  displayName: string;
}

export type ShopperRole = 'Shopper' | 'CatalogAdmin' | 'ProductManager';
