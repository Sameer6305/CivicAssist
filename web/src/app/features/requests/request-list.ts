import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { PRIORITIES, Priority, RequestStatus, STATUSES } from '../../core/models';
import { problemMessage } from '../../core/notify.service';
import { PriorityBadge, STATUS_LABELS, StatusBadge } from '../../shared/badges';

const STAFF_COLUMNS = ['id', 'title', 'category', 'department', 'priority', 'status', 'assignedTo', 'createdAt'];
const CITIZEN_COLUMNS = ['id', 'title', 'category', 'status', 'createdAt'];

@Component({
  selector: 'app-request-list',
  imports: [
    DatePipe,
    RouterLink,
    MatTableModule,
    MatPaginatorModule,
    MatFormFieldModule,
    MatSelectModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    StatusBadge,
    PriorityBadge,
  ],
  template: `
    <div class="flex flex-wrap items-center justify-between gap-4 mb-4">
      <div>
        <h1 class="text-2xl font-semibold">{{ isStaff() ? 'Service requests' : 'My requests' }}</h1>
        <p class="text-slate-600 text-sm">{{ total() }} request{{ total() === 1 ? '' : 's' }}</p>
      </div>
      @if (!isStaff()) {
        <a mat-flat-button routerLink="/requests/new"><mat-icon>add</mat-icon> New request</a>
      }
    </div>

    <div class="flex flex-wrap gap-3 mb-2">
      <mat-form-field appearance="outline" subscriptSizing="dynamic" class="w-44">
        <mat-label>Status</mat-label>
        <mat-select [value]="status()" (valueChange)="setFilter(status, $event)">
          <mat-option [value]="null">All</mat-option>
          @for (s of statuses; track s) {
            <mat-option [value]="s">{{ statusLabels[s] }}</mat-option>
          }
        </mat-select>
      </mat-form-field>

      @if (isStaff()) {
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="w-56">
          <mat-label>Department</mat-label>
          <mat-select [value]="departmentId()" (valueChange)="setFilter(departmentId, $event)">
            <mat-option [value]="null">All</mat-option>
            @for (d of departments(); track d.id) {
              <mat-option [value]="d.id">{{ d.name }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="w-40">
          <mat-label>Priority</mat-label>
          <mat-select [value]="priority()" (valueChange)="setFilter(priority, $event)">
            <mat-option [value]="null">All</mat-option>
            @for (p of priorities; track p) {
              <mat-option [value]="p">{{ p }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
      }

      @if (hasFilters()) {
        <button mat-button (click)="clearFilters()" class="self-center"><mat-icon>filter_alt_off</mat-icon> Clear</button>
      }
    </div>

    <div class="rounded-xl border border-slate-200 bg-white overflow-hidden">
      <div class="h-1">
        @if (requests.isLoading()) {
          <mat-progress-bar mode="indeterminate" />
        }
      </div>

      @if (requests.error(); as err) {
        <div class="p-6 text-red-700" role="alert">
          {{ message(err) }}
          <button mat-button (click)="requests.reload()">Retry</button>
        </div>
      }

      <div class="overflow-x-auto">
        <table mat-table [dataSource]="items()" class="w-full">
          <ng-container matColumnDef="id">
            <th mat-header-cell *matHeaderCellDef class="w-16">#</th>
            <td mat-cell *matCellDef="let r" class="text-slate-500">{{ r.id }}</td>
          </ng-container>

          <ng-container matColumnDef="title">
            <th mat-header-cell *matHeaderCellDef>Title</th>
            <td mat-cell *matCellDef="let r">
              <div class="font-medium">{{ r.title }}</div>
              <div class="text-xs text-slate-500 truncate max-w-xs">{{ r.location }}</div>
            </td>
          </ng-container>

          <ng-container matColumnDef="category">
            <th mat-header-cell *matHeaderCellDef>Category</th>
            <td mat-cell *matCellDef="let r">
              @if (r.categoryName) { {{ r.categoryName }} } @else { <span class="text-xs text-slate-400">Awaiting triage</span> }
            </td>
          </ng-container>

          <ng-container matColumnDef="department">
            <th mat-header-cell *matHeaderCellDef>Department</th>
            <td mat-cell *matCellDef="let r">{{ r.departmentName ?? '—' }}</td>
          </ng-container>

          <ng-container matColumnDef="priority">
            <th mat-header-cell *matHeaderCellDef>Priority</th>
            <td mat-cell *matCellDef="let r"><app-priority-badge [priority]="r.priority" /></td>
          </ng-container>

          <ng-container matColumnDef="status">
            <th mat-header-cell *matHeaderCellDef>Status</th>
            <td mat-cell *matCellDef="let r"><app-status-badge [status]="r.status" /></td>
          </ng-container>

          <ng-container matColumnDef="assignedTo">
            <th mat-header-cell *matHeaderCellDef>Assignee</th>
            <td mat-cell *matCellDef="let r">{{ r.assignedToName ?? '—' }}</td>
          </ng-container>

          <ng-container matColumnDef="createdAt">
            <th mat-header-cell *matHeaderCellDef>Created</th>
            <td mat-cell *matCellDef="let r" class="whitespace-nowrap">{{ r.createdAt | date: 'd MMM, HH:mm' }}</td>
          </ng-container>

          <tr mat-header-row *matHeaderRowDef="columns()"></tr>
          <tr mat-row *matRowDef="let r; columns: columns()" (click)="open(r.id)"
              class="cursor-pointer hover:bg-slate-50"></tr>
          <tr class="mat-row" *matNoDataRow>
            <td class="p-8 text-center text-slate-500" [attr.colspan]="columns().length">
              @if (!requests.isLoading()) { No requests match these filters. }
            </td>
          </tr>
        </table>
      </div>

      <mat-paginator
        [length]="total()"
        [pageIndex]="page() - 1"
        [pageSize]="pageSize()"
        [pageSizeOptions]="[10, 20, 50]"
        (page)="onPage($event)"
        aria-label="Select page" />
    </div>
  `,
})
export class RequestList {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);

  protected readonly isStaff = inject(AuthService).isStaff;
  protected readonly statuses = STATUSES;
  protected readonly priorities = PRIORITIES;
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly departments = toSignal(this.api.departments$, { initialValue: [] });

  protected readonly status = signal<RequestStatus | null>(null);
  protected readonly departmentId = signal<number | null>(null);
  protected readonly priority = signal<Priority | null>(null);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);

  /** Re-fetches automatically whenever any filter or paging signal changes. */
  protected readonly requests = rxResource({
    params: () => ({
      status: this.status(),
      departmentId: this.departmentId(),
      priority: this.priority(),
      page: this.page(),
      pageSize: this.pageSize(),
    }),
    stream: ({ params }) => this.api.listRequests(params),
  });

  protected readonly items = computed(() => (this.requests.hasValue() ? this.requests.value().items : []));
  protected readonly total = computed(() => (this.requests.hasValue() ? this.requests.value().total : 0));
  protected readonly columns = computed(() => (this.isStaff() ? STAFF_COLUMNS : CITIZEN_COLUMNS));
  protected readonly hasFilters = computed(
    () => this.status() !== null || this.departmentId() !== null || this.priority() !== null,
  );

  protected setFilter<T>(filter: { set(value: T): void }, value: T): void {
    filter.set(value);
    this.page.set(1);
  }

  protected clearFilters(): void {
    this.status.set(null);
    this.departmentId.set(null);
    this.priority.set(null);
    this.page.set(1);
  }

  protected onPage(e: PageEvent): void {
    this.pageSize.set(e.pageSize);
    this.page.set(e.pageIndex + 1);
  }

  protected open(id: number): void {
    this.router.navigate(['/requests', id]);
  }

  protected message(err: unknown): string {
    return problemMessage(err);
  }
}
