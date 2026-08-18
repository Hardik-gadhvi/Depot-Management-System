/**
 * Mirrors `Core.DTOs.LoginResponseDto`.
 *
 * The previous version declared `expiresIn`, `userId` and `role`, none of which
 * the API returns — they were always `undefined`. Expiry and identity are read
 * from the access token's claims instead.
 */
export interface LoginResponse {
  accessToken: string;
  refreshToken: string;
}
