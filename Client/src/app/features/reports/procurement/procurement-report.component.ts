import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';

import { exportFileName, saveBlob } from '../../../core/http/download';
import { ApiError } from '../../../core/models/api-error';
import { Depot, PurchaseRequestStatus, purchaseRequestStatusTone } from '../../../core/models/domain';
import { ProcurementReport, ProcurementSummaryQuery } from '../../../core/models/reports';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { ReportService } from '../../../core/services/report.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';

/**
 * Procurement over a period: what was raised, ordered and received.
 *
 * The date range defaults to the last thirty days rather than to everything.
 * A report with no bounds answers "since the system was installed", which is
 * almost never the question, and gets slower every month it is not asked.
 */
@Component({
  selector: 'app-procurement-report',
  standalone: true,
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatTooltipModule,
    EmptyStateComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './procurement-report.component.html',
  styleUrl: './procurement-report.component.scss'
})
export class ProcurementReportComponent implements OnInit {
  private readonly reports = inject(ReportService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);

  readonly report = signal<ProcurementReport | null>(null);
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly exporting = signal(false);
  readonly error = signal<string | null>(null);

  readonly fromDate = new FormControl(isoDaysAgo(30), { nonNullable: true });
  readonly toDate = new FormControl(isoDaysAgo(0), { nonNullable: true });

  depotId = '';

  readonly tone = purchaseRequestStatusTone;

  /** Nothing happened in the period at all — worth saying rather than showing zeros. */
  readonly isEmpty = computed(() => {
    const report = this.report();

    return report !== null && report.requests === 0 && report.orders === 0 && report.receipts === 0;
  });

  ngOnInit(): void {
    this.inventory.getDepots().subscribe({
      next: depots => this.depots.set(depots),
      error: () => this.depots.set([])
    });

    this.load();
  }

  onDepotChange(depotId: string): void {
    this.depotId = depotId;
    this.load();
  }

  /** Applied on demand rather than on every keystroke — a half-typed date is not a range. */
  apply(): void {
    this.load();
  }

  statusTone(statusId: number) {
    return this.tone(statusId as PurchaseRequestStatus);
  }

  exportCsv(): void {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);

    this.reports.exportProcurement(this.currentQuery()).subscribe({
      next: blob => {
        saveBlob(blob, exportFileName('procurement'));
        this.exporting.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.exporting.set(false);
      }
    });
  }

  private currentQuery(): ProcurementSummaryQuery {
    return {
      fromDate: this.fromDate.value || undefined,
      toDate: this.toDate.value || undefined,
      depotId: this.depotId || undefined
    };
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.reports.getProcurement(this.currentQuery()).subscribe({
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

/** A date input wants `yyyy-MM-dd`, and so does the API's date binding. */
function isoDaysAgo(days: number): string {
  const date = new Date();
  date.setDate(date.getDate() - days);

  return date.toISOString().slice(0, 10);
}
