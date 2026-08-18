import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { debounceTime, distinctUntilChanged, switchMap } from 'rxjs';

import { MIN_SEARCH_LENGTH, SearchHit, SearchResults, iconForHit, queryParamsForHit, routeForHit } from '../../../core/models/search';
import { SearchService } from '../../../core/services/search.service';

/**
 * The command palette behind the header search and Ctrl+K.
 *
 * A dialog rather than a dropdown attached to the input: it takes focus
 * deliberately, traps it while open, and restores it on close — all of which
 * Material's dialog already does correctly and which a hand-rolled panel gets
 * subtly wrong every time.
 *
 * The hit list is flattened alongside the grouped one so that "next result"
 * means the next result, not the next result within this group. Grouping is a
 * heading; it is not a navigation boundary.
 */
@Component({
  selector: 'app-search-palette',
  standalone: true,
  imports: [ReactiveFormsModule, MatDialogModule, MatIconModule, MatProgressBarModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './search-palette.component.html',
  styleUrl: './search-palette.component.scss'
})
export class SearchPaletteComponent {
  private readonly search = inject(SearchService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly dialogRef = inject(MatDialogRef<SearchPaletteComponent>);

  readonly term = new FormControl('', { nonNullable: true });

  readonly results = signal<SearchResults | null>(null);
  readonly searching = signal(false);

  readonly minimumLength = MIN_SEARCH_LENGTH;
  readonly icon = iconForHit;

  /** Every hit in display order, so the arrow keys cross group boundaries. */
  readonly flatHits = computed<SearchHit[]>(() =>
    this.results()?.groups.flatMap(group => group.hits) ?? []
  );

  readonly activeIndex = signal(0);

  readonly tooShort = computed(() => {
    const value = this.term.value.trim();
    return value.length > 0 && value.length < MIN_SEARCH_LENGTH;
  });

  readonly noResults = computed(() => {
    const results = this.results();
    return results !== null && results.query.length >= MIN_SEARCH_LENGTH && results.totalHits === 0;
  });

  constructor() {
    this.term.valueChanges
      .pipe(
        debounceTime(200),
        distinctUntilChanged(),
        // switchMap, not mergeMap: a slower earlier request must not be allowed
        // to land after a faster later one and replace newer results with older.
        switchMap(value => {
          const trimmed = value.trim();

          if (trimmed.length < MIN_SEARCH_LENGTH) {
            this.results.set(null);
            this.searching.set(false);
            return [];
          }

          this.searching.set(true);
          return this.search.search(trimmed);
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: results => {
          this.results.set(results);
          this.activeIndex.set(0);
          this.searching.set(false);
        },
        error: () => {
          // A failed search shows the empty state rather than an error dialog on
          // top of a dialog. The user's next keystroke retries it anyway.
          this.results.set(null);
          this.searching.set(false);
        }
      });
  }

  /**
   * Pointing at a row makes it the one Enter would open.
   *
   * Without this the mouse highlights one row while the keyboard is on another,
   * and pressing Enter opens the one the user is not looking at.
   */
  setActive(hit: SearchHit): void {
    const index = this.flatHits().indexOf(hit);

    if (index >= 0) {
      this.activeIndex.set(index);
    }
  }

  isActive(hit: SearchHit): boolean {
    return this.flatHits()[this.activeIndex()] === hit;
  }

  /** Wraps at both ends, which is what makes a short list quick to cycle. */
  moveDown(event: Event): void {
    event.preventDefault();

    const count = this.flatHits().length;
    if (count > 0) {
      this.activeIndex.update(index => (index + 1) % count);
    }
  }

  moveUp(event: Event): void {
    event.preventDefault();

    const count = this.flatHits().length;
    if (count > 0) {
      this.activeIndex.update(index => (index - 1 + count) % count);
    }
  }

  openActive(): void {
    const hit = this.flatHits()[this.activeIndex()];

    if (hit) {
      this.open(hit);
    }
  }

  open(hit: SearchHit): void {
    // Closed before navigating: the dialog restores focus to whatever opened it,
    // and doing that after a route change would drag focus back off the new page.
    this.dialogRef.close();

    this.router.navigate(routeForHit(hit), { queryParams: queryParamsForHit(hit) });
  }
}
