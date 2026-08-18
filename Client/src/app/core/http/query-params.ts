import { HttpParams } from '@angular/common/http';

/**
 * Turns a query object into HttpParams, dropping anything unset.
 *
 * Omitting empty values matters: sending `search=` would make the server apply
 * an empty filter rather than none, and it keeps the URL clean enough that a
 * filtered list view can be bookmarked and shared.
 */
export function toHttpParams(query: Record<string, unknown> | undefined): HttpParams {
  let params = new HttpParams();

  if (!query) {
    return params;
  }

  for (const [key, value] of Object.entries(query)) {
    if (value === null || value === undefined || value === '') {
      continue;
    }

    if (Array.isArray(value)) {
      for (const entry of value) {
        if (entry !== null && entry !== undefined && entry !== '') {
          params = params.append(key, String(entry));
        }
      }
      continue;
    }

    if (value instanceof Date) {
      params = params.set(key, value.toISOString());
      continue;
    }

    params = params.set(key, String(value));
  }

  return params;
}
