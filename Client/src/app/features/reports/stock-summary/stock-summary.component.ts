import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';

import { exportFileName, saveBlob } from '../../../core/http/download';
import { ApiError } from '../../../core/models/api-error';
import { Depot, StockStatusFilter } from '../../../core/models/domain';
import { StockGrouping, StockSummary, StockSummaryQuery } from '../../../core/models/reports';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { ReportService } from '../../../core/services/report.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

/**
 * Stock, counted rather than listed.
 *
 * Two lenses on the same figures — by depot or by category — because "which
 * depot is short" and "which kind of part is short" are different questions and
 * the answer to one does not imply the other.
 */
@Component({
  selector: 'app-stock-summary',
  standalone: true,
  imports: [
    DecimalPipe,
    RouterLink,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatIconModule,
    MatSelectModule,
    MatTooltipModule,
    EmptyStateComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './stock-summary.component.html',
  styleUrl: './stock-summary.component.scss'
})
export class StockSummaryComponent implements OnInit {
  private readonly reports = inject(ReportService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);

  readonly report = signal<StockSummary | null>(null);
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly exporting = signal(false);
  readonly error = signal<string | null>(null);

  readonly grouping = StockGrouping;

  /** Lets a count link through to the rows behind it. */
  readonly belowReorder = StockStatusFilter.BelowReorder;
  readonly zeroStock = StockStatusFilter.Zero;
  readonly negativeStock = StockStatusFilter.Negative;

  groupBy: StockGrouping = StockGrouping.Depot;
  depotId = '';

  private query: StockSummaryQuery = { groupBy: StockGrouping.Depot };

  ngOnInit(): void {
    this.inventory.getDepots().subscribe({
      next: depots => this.depots.set(depots),
      error: () => this.depots.set([])
    });

    this.load();
  }

  onGroupingChange(groupBy: StockGrouping): void {
    this.groupBy = groupBy;
    this.query = { ...this.query, groupBy };
    this.load();
  }

  onDepotChange(depotId: string): void {
    this.depotId = depotId;
    this.query = { ...this.query, depotId: depotId || undefined };
    this.load();
  }

  /** The label for the first column, which is the whole point of the grouping. */
  groupHeader(): string {
    return this.groupBy === StockGrouping.Category ? 'Category' : 'Depot';
  }

  exportCsv(): void {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);

    this.reports.exportStockSummary(this.query).subscribe({
      next: blob => {
        saveBlob(
          blob,
          exportFileName(
            this.groupBy === StockGrouping.Category ? 'stock-by-category' : 'stock-by-depot'
          )
        );
        this.exporting.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.exporting.set(false);
      }
    });
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.reports.getStockSummary(this.query).subscribe({
      next: report => {
        this.report.set(report);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
