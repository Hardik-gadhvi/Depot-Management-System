/**
 * Mirrors the role names seeded by `Infrastructure.Data.DataContextSeed`.
 * Kept as a const object rather than a TS enum so the values are the exact
 * strings that appear in the JWT role claim.
 */
export const UserRole = {
  Admin: 'Admin',
  DivisionManager: 'DivisionManager',
  DepotManager: 'DepotManager'
} as const;

export type UserRole = (typeof UserRole)[keyof typeof UserRole];

/** The authenticated principal, as decoded from the access token's claims. */
export interface CurrentUser {
  id: string;
  userName: string;
  email: string;
  roles: string[];
}
