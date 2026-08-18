/**
 * Mirrors `Application.Common.PagedResponse<T>`.
 *
 * Every list endpoint returns this rather than a bare array, so a grid never
 * has to guess whether there is more data.
 */
export interface PagedResponse<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

/**
 * Mirrors `Application.Common.PageRequest`. `pageSize` is clamped to 100 by the
 * server regardless of what is sent.
 */
export interface PageRequest {
  pageNumber?: number;
  pageSize?: number;
  search?: string;
  sortBy?: string;
  sortDescending?: boolean;
}

export const DEFAULT_PAGE_SIZE = 20;

export function emptyPage<T>(pageSize = DEFAULT_PAGE_SIZE): PagedResponse<T> {
  return {
    items: [],
    pageNumber: 1,
    pageSize,
    totalCount: 0,
    totalPages: 0,
    hasPreviousPage: false,
    hasNextPage: false
  };
}
