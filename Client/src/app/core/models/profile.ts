/** Mirrors `Application.DTOs.ProfileDto`. */
export interface Profile {
  id: string;
  userName: string;
  email: string;
  phoneNumber: string | null;
  createdAt: string;
  /** False when there is nothing to fetch, so the client can skip the request. */
  hasPhoto: boolean;
  /** Changes with the photo; appended to the fetch to defeat a stale cache entry. */
  photoVersion: string | null;
  roles: string[];
}

export interface UpdateProfile {
  userName: string;
  phoneNumber?: string | null;
}

export interface ChangeEmail {
  newEmail: string;
  currentPassword: string;
}

export interface ChangePassword {
  currentPassword: string;
  newPassword: string;
}

export type ThemePreference = 'light' | 'dark' | 'system';

export interface Preferences {
  theme: ThemePreference;
  defaultDepotId: string | null;
  defaultPageSize: number;
}

/** Mirrors the server's own limit, so the picker refuses before the upload does. */
export const MAX_PHOTO_BYTES = 2 * 1024 * 1024;

/** Mirrors `Core.Common.ImageFormat.AcceptedTypes`. */
export const ACCEPTED_PHOTO_TYPES = 'image/jpeg,image/png,image/webp';

export const PAGE_SIZE_OPTIONS = [10, 20, 50, 100];
