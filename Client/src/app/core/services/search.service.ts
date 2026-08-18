import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';
import { SearchResults } from '../models/search';

/**
 * The header search.
 *
 * One request returning every kind of hit, grouped. Asking five endpoints and
 * racing the answers would render the groups in whatever order they happened to
 * land, which on a palette that moves under the keyboard is worse than slower.
 */
@Injectable({ providedIn: 'root' })
export class SearchService {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  search(term: string): Observable<SearchResults> {
    return this.http.get<SearchResults>(`${this.api}/search`, { params: { q: term } });
  }
}
