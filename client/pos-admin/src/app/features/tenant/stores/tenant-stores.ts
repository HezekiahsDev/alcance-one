import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatTableModule } from '@angular/material/table';
import { Api } from '../../../core/api/generated/api';
import { listTenantStores } from '../../../core/api/generated/fn/tenant/list-tenant-stores';
import { StoreSummary } from '../../../core/api/generated/models/store-summary';

@Component({
  selector: 'app-tenant-stores',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatTableModule],
  template: `
    <h1>Stores</h1>
    @if (error()) {
      <p role="alert">Could not load stores.</p>
    } @else {
      <table mat-table [dataSource]="stores()">
        <ng-container matColumnDef="name">
          <th mat-header-cell *matHeaderCellDef>Name</th>
          <td mat-cell *matCellDef="let store">{{ store.name }}</td>
        </ng-container>
        <ng-container matColumnDef="slug">
          <th mat-header-cell *matHeaderCellDef>Slug</th>
          <td mat-cell *matCellDef="let store">{{ store.slug }}</td>
        </ng-container>
        <ng-container matColumnDef="currencyCode">
          <th mat-header-cell *matHeaderCellDef>Currency</th>
          <td mat-cell *matCellDef="let store">{{ store.currencyCode }}</td>
        </ng-container>
        <ng-container matColumnDef="timeZoneId">
          <th mat-header-cell *matHeaderCellDef>Time zone</th>
          <td mat-cell *matCellDef="let store">{{ store.timeZoneId }}</td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
      </table>
    }
  `,
})
export class TenantStores {
  private readonly api = inject(Api);

  protected readonly columns = ['name', 'slug', 'currencyCode', 'timeZoneId'];
  protected readonly stores = signal<StoreSummary[]>([]);
  protected readonly error = signal(false);

  constructor() {
    this.api.invoke(listTenantStores).then(
      (stores) => this.stores.set(stores),
      () => this.error.set(true),
    );
  }
}
