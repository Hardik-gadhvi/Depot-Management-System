import { CurrentUser } from '../models/user-role';

interface JwtPayload {
  readonly [claim: string]: unknown;
  readonly exp?: number;
}

// The .NET side issues ClaimTypes.NameIdentifier and ClaimTypes.Role, which
// serialise to these URIs rather than to short names.
const CLAIM_NAME_ID =
  'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier';
const CLAIM_ROLE =
  'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
const CLAIM_EMAIL = 'email';
const CLAIM_USERNAME = 'username';

/**
 * Decodes a JWT payload without verifying it.
 *
 * This is for display and navigation only — deciding which menu items to show.
 * The signature is verified by the API on every request, and authorization is
 * enforced there. Nothing here may be treated as a security boundary.
 */
export function decodeJwt(token: string): JwtPayload | null {
  const payload = token.split('.')[1];

  if (!payload) {
    return null;
  }

  try {
    // base64url → base64, then decode as UTF-8 so non-ASCII names survive.
    const base64 = payload.replace(/-/g, '+').replace(/_/g, '/');
    const binary = atob(base64);
    const bytes = Uint8Array.from(binary, char => char.charCodeAt(0));

    return JSON.parse(new TextDecoder().decode(bytes)) as JwtPayload;
  } catch {
    return null;
  }
}

export function userFromToken(token: string): CurrentUser | null {
  const payload = decodeJwt(token);

  if (!payload) {
    return null;
  }

  const id = asString(payload[CLAIM_NAME_ID]) ?? asString(payload['sub']);

  if (!id) {
    return null;
  }

  return {
    id,
    userName: asString(payload[CLAIM_USERNAME]) ?? '',
    email: asString(payload[CLAIM_EMAIL]) ?? '',
    roles: asStringArray(payload[CLAIM_ROLE])
  };
}

/** True when the token is absent, unparseable, or past its `exp`. */
export function isTokenExpired(token: string): boolean {
  const payload = decodeJwt(token);

  if (!payload?.exp) {
    return true;
  }

  return payload.exp * 1000 <= Date.now();
}

function asString(value: unknown): string | null {
  return typeof value === 'string' ? value : null;
}

// A single role serialises as a string; multiple roles as an array.
function asStringArray(value: unknown): string[] {
  if (typeof value === 'string') {
    return [value];
  }

  if (Array.isArray(value)) {
    return value.filter((item): item is string => typeof item === 'string');
  }

  return [];
}
