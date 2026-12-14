import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { rxResource, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { Router, RouterLink } from '@angular/router';
import { Observable, debounceTime, distinctUntilChanged, map } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { PRIORITIES, Priority, RequestStatus, STATUSES } from '../../core/models';
import { problemMessage } from '../../core/notify.service';
import { PriorityBadge, STATUS_LABELS, StatusBadge } from '../../shared/badges';
import { RequestPage, RequestsGraphQL, SortField, StaffRequestQuery } from './requests-graphql';

const STAFF_COLUMNS = ['id', 'title', 'category', 'department', 'priority', 'status', 'assignedTo', 'createdAt'];
const CITIZEN_COLUMNS = ['id', 'title', 'category', 'status', 'createdAt'];
const SORTABLE: SortField[] = ['id', 'title', 'status', 'createdAt'];

/**
 * Staff: data comes from GraphQL (filter + search + sort + cursor paging in one query).
 * Citizens: data comes from REST GET /api/requests (their own requests, offset paging).
 */
@Component({
  selector: 'app-request-list',
  imports: [
    DatePipe,
    RouterLink,
    MatTableModule,
    MatSortModule,
    MatPaginatorModule,
    MatFormFieldModule,
    MatInputModule,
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
      @if (isStaff()) {
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="w-64">
          <mat-label>Search title or location</mat-label>
          <mat-icon matPrefix class="mr-1">search</mat-icon>
          <input matInput [value]="searchInput()" (input)="onSearch($any($event.target).value)" />
        </mat-form-field>
      }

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
        <table mat-table [dataSource]="rows()" matSort [matSortDisabled]="!isStaff()" (matSortChange)="onSort($event)" class="w-full">
          <ng-container matColumnDef="id">
            <th mat-header-cell *matHeaderCellDef mat-sort-header class="w-16">#</th>
            <td mat-cell *matCellDef="let r" class="text-slate-500">{{ r.id }}</td>
          </ng-container>

          <ng-container matColumnDef="title">
            <th mat-header-cell *matHeaderCellDef mat-sort-header>Title</th>
            <td mat-cell *matCellDef="let r">
              <div class="font-medium">{{ r.title }}</div>
              <div class="text-xs text-slate-500 truncate max-w-xs">{{ r.location }}</div>
            </td>
          </ng-container>

          <ng-container matColumnDef="category">
            <th mat-header-cell *matHeaderCellDef>Category</th>
            <td mat-cell *matCellDef="let r">
              @if (r.categoryName) { {{ r.categoryName }} }
              @else if (r.triageStatus === 'Failed') { <span class="text-xs text-amber-700">Needs manual triage</span> }
              @else { <span class="text-xs text-slate-400">Awaiting triage</span> }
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
            <th mat-header-cell *matHeaderCellDef mat-sort-header>Status</th>
            <td mat-cell *matCellDef="let r"><app-status-badge [status]="r.status" /></td>
          </ng-container>

          <ng-container matColumnDef="assignedTo">
            <th mat-header-cell *matHeaderCellDef>Assignee</th>
            <td mat-cell *matCellDef="let r">{{ r.assignedToName ?? '—' }}</td>
          </ng-container>

          <ng-container matColumnDef="createdAt">
            <th mat-header-cell *matHeaderCellDef mat-sort-header start="desc">Created</th>
            <td mat-cell *matCellDef="let r" class="whitespace-nowrap">{{ r.createdAt | date: 'd MMM, HH:mm' }}</td>
          </ng-container>

          <tr mat-header-row *matHeaderRowDef="columns()"></tr>
          <tr mat-row *matRowDef="let r; columns: columns()" (click)="open(r.id)" class="cursor-pointer hover:bg-slate-50"></tr>
          <tr class="mat-row" *matNoDataRow>
            <td class="p-8 text-center text-slate-500" [attr.colspan]="columns().length">
              @if (!requests.isLoading()) { No requests match these filters. }
            </td>
          </tr>
        </table>
      </div>

      <mat-paginator
        [length]="total()"
        [pageIndex]="pageIndex()"
        [pageSize]="pageSize()"
        [pageSizeOptions]="[10, 20, 50]"
        (page)="onPage($event)"
        aria-label="Select page" />
    </div>
  `,
})
export class RequestList {
  private readonly api = inject(ApiService);
  private readonly graph = inject(RequestsGraphQL);
  private readonly router = inject(Router);

  protected readonly isStaff = inject(AuthService).isStaff;
  protected readonly statuses = STATUSES;
  protected readonly priorities = PRIORITIES;
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly departments = toSignal(this.api.departments$, { initialValue: [] });

  protected readonly status = signal<RequestStatus | null>(null);
  protected readonly departmentId = signal<number | null>(null);
  protected readonly priority = signal<Priority | null>(null);
  protected readonly searchInput = signal('');
  private readonly search = toSignal(
    toObservable(this.searchInput).pipe(debounceTime(300), map((s) => s.trim()), distinctUntilChanged()),
    { initialValue: '' },
  );
  private readonly sort = signal<StaffRequestQuery['sort']>(null);
  protected readonly pageIndex = signal(0);
  protected readonly pageSize = signal(20);
  private readonly cursor = signal<StaffRequestQuery['cursor']>(null);

  /** Re-fetches automatically whenever any filter, sort or paging signal changes. */
  protected readonly requests = rxResource({
    params: () => ({
      staff: this.isStaff(),
      status: this.status(),
      departmentId: this.departmentId(),
      priority: this.priority(),
      search: this.search(),
      sort: this.sort(),
      pageSize: this.pageSize(),
      pageIndex: this.pageIndex(),
      cursor: this.cursor(),
    }),
    stream: ({ params }): Observable<RequestPage> =>
      params.staff ? this.graph.load(params) : this.loadCitizenPage(params.status, params.pageIndex, params.pageSize),
  });

  protected readonly rows = computed(() => (this.requests.hasValue() ? this.requests.value().rows : []));
  protected readonly total = computed(() => (this.requests.hasValue() ? this.requests.value().total : 0));
  protected readonly columns = computed(() => (this.isStaff() ? STAFF_COLUMNS : CITIZEN_COLUMNS));
  protected readonly hasFilters = computed(
    () => this.status() !== null || this.departmentId() !== null || this.priority() !== null || this.search() !== '',
  );

  protected setFilter<T>(filter: { set(value: T): void }, value: T): void {
    filter.set(value);
    this.resetPaging();
  }

  protected onSearch(value: string): void {
    this.searchInput.set(value);
    this.resetPaging();
  }

  protected clearFilters(): void {
    this.status.set(null);
    this.departmentId.set(null);
    this.priority.set(null);
    this.searchInput.set('');
    this.resetPaging();
  }

  protected onSort(e: Sort): void {
    const field = e.active as SortField;
    this.sort.set(e.direction && SORTABLE.includes(field) ? { field, direction: e.direction === 'asc' ? 'ASC' : 'DESC' } : null);
    this.resetPaging();
  }

  protected onPage(e: PageEvent): void {
    if (e.pageSize !== this.pageSize()) {
      this.pageSize.set(e.pageSize);
      this.resetPaging();
      return;
    }
    const page = this.requests.hasValue() ? this.requests.value() : null;
    if (this.isStaff() && page) {
      // Cursor paging moves one page at a time from the current page's edges.
      this.cursor.set(
        e.pageIndex > (e.previousPageIndex ?? 0)
          ? page.endCursor ? { after: page.endCursor } : null
          : e.pageIndex === 0 || !page.startCursor ? null : { before: page.startCursor },
      );
    }
    this.pageIndex.set(e.pageIndex);
  }

  protected open(id: number): void {
    this.router.navigate(['/requests', id]);
  }

  protected message(err: unknown): string {
    return problemMessage(err);
  }

  private resetPaging(): void {
    this.pageIndex.set(0);
    this.cursor.set(null);
  }

  private loadCitizenPage(status: RequestStatus | null, pageIndex: number, pageSize: number): Observable<RequestPage> {
    return this.api.listRequests({ status, page: pageIndex + 1, pageSize }).pipe(
      map((res) => ({
        rows: res.items,
        total: res.total,
        hasNextPage: res.page * res.pageSize < res.total,
        hasPreviousPage: res.page > 1,
        startCursor: null,
        endCursor: null,
      })),
    );
  }
}
