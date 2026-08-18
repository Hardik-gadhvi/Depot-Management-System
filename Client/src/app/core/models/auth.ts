import { CurrentUser } from './user-role';

/**
 * Mirrors `Core.DTOs.AuthResponseDto`.
 *
 * There is no refreshToken field by design — the refresh token is delivered as
 * an httpOnly cookie and is never visible to JavaScript.
 */
export interface AuthResponse {
  accessToken: string;
  /** ISO-8601 UTC. Lets the client refresh before the token actually expires. */
  accessTokenExpiresAt: string;
  user: CurrentUser;
}
