import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatTableModule } from '@angular/material/table';
import { Api } from '../../../core/api/generated/api';
import { listVendorTenants } from '../../../core/api/generated/fn/vendor/list-vendor-tenants';
import { TenantSummary } from '../../../core/api/generated/models/tenant-summary';

@Component({
  selector: 'app-vendor-tenants',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, MatTableModule],
  template: `
    <h1>Tenants</h1>
    @if (error()) {
      <p role="alert">Could not load tenants.</p>
    } @else {
      <table mat-table [dataSource]="tenants()">
        <ng-container matColumnDef="name">
          <th mat-header-cell *matHeaderCellDef>Name</th>
          <td mat-cell *matCellDef="let tenant">{{ tenant.name }}</td>
        </ng-container>
        <ng-container matColumnDef="slug">
          <th mat-header-cell *matHeaderCellDef>Slug</th>
          <td mat-cell *matCellDef="let tenant">{{ tenant.slug }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let tenant">{{ tenant.status }}</td>
        </ng-container>
        <ng-container matColumnDef="createdAtUtc">
          <th mat-header-cell *matHeaderCellDef>Created</th>
          <td mat-cell *matCellDef="let tenant">{{ tenant.createdAtUtc | date: 'mediumDate' }}</td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
      </table>
    }
  `,
})
export class VendorTenants {
  private readonly api = inject(Api);

  protected readonly columns = ['name', 'slug', 'status', 'createdAtUtc'];
  protected readonly tenants = signal<TenantSummary[]>([]);
  protected readonly error = signal(false);

  constructor() {
    this.api.invoke(listVendorTenants).then(
      (tenants) => this.tenants.set(tenants),
      () => this.error.set(true),
    );
  }
}
