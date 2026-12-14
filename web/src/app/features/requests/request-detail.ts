import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { ErrorStateMatcher } from '@angular/material/core';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { Observable, of } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { HistoryEntry, PRIORITIES, Priority, RequestStatus, ServiceRequest, StaffUser } from '../../core/models';
import { NotifyService, problemMessage } from '../../core/notify.service';
import { PriorityBadge, STATUS_LABELS, StatusBadge } from '../../shared/badges';
import { TriagePanel } from './triage-panel';

/**
 * Action forms are reset after every successful save, but Angular keeps their 'submitted' flag,
 * which would paint empty required fields red. Only flag fields the user actually edited.
 */
class DirtyOnlyErrorStateMatcher implements ErrorStateMatcher {
  isErrorState(control: AbstractControl | null): boolean {
    return !!control && control.invalid && control.dirty;
  }
}

/** Mirrors RequestWorkflow.cs on the API. 'Assigned' is only set through the assign action. */
const NEXT_STATUSES: Record<RequestStatus, RequestStatus[]> = {
  Open: ['InProgress', 'Resolved', 'Closed'],
  Assigned: ['InProgress', 'Resolved', 'Closed'],
  InProgress: ['Resolved', 'Closed'],
  Resolved: ['InProgress', 'Closed'],
  Closed: [],
};

@Component({
  selector: 'app-request-detail',
  imports: [
    DatePipe,
    RouterLink,
    ReactiveFormsModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatProgressBarModule,
    StatusBadge,
    PriorityBadge,
    TriagePanel,
  ],
  providers: [{ provide: ErrorStateMatcher, useClass: DirtyOnlyErrorStateMatcher }],
  template: `
    <a mat-button routerLink="/requests" class="!mb-2 !-ml-3"><mat-icon>arrow_back</mat-icon> Back to requests</a>

    @if (detail.isLoading() && !detail.hasValue()) {
      <mat-progress-bar mode="indeterminate" />
    }

    @if (detail.error(); as err) {
      <div class="rounded-xl border border-red-200 bg-red-50 p-6 text-red-800" role="alert">{{ message(err) }}</div>
    }

    @if (request(); as r) {
      <div class="grid gap-6 lg:grid-cols-3">
        <!-- Left: request + history -->
        <div class="lg:col-span-2 flex flex-col gap-6">
          <mat-card appearance="outlined">
            <mat-card-content class="!pt-5">
              <div class="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <p class="text-sm text-slate-500">Request #{{ r.id }}</p>
                  <h1 class="text-2xl font-semibold">{{ r.title }}</h1>
                </div>
                <div class="flex gap-2 items-center">
                  <app-priority-badge [priority]="r.priority" />
                  <app-status-badge [status]="r.status" />
                </div>
              </div>

              <p class="mt-4 whitespace-pre-line text-slate-800">{{ r.description }}</p>

              <dl class="mt-6 grid grid-cols-1 sm:grid-cols-2 gap-x-6 gap-y-3 text-sm">
                <div><dt class="text-slate-500">Location</dt><dd>{{ r.location }}</dd></div>
                <div><dt class="text-slate-500">Submitted by</dt><dd>{{ r.citizenName }}</dd></div>
                <div><dt class="text-slate-500">Category</dt><dd>{{ r.categoryName ?? 'Awaiting triage' }}</dd></div>
                <div><dt class="text-slate-500">Department</dt><dd>{{ r.departmentName ?? '—' }}</dd></div>
                <div><dt class="text-slate-500">Assigned to</dt><dd>{{ r.assignedToName ?? 'Unassigned' }}</dd></div>
                <div><dt class="text-slate-500">Triage</dt><dd>{{ triageLabel(r.triageStatus) }}</dd></div>
                <div><dt class="text-slate-500">Created</dt><dd>{{ r.createdAt | date: 'medium' }}</dd></div>
                <div><dt class="text-slate-500">Resolved</dt><dd>{{ r.resolvedAt ? (r.resolvedAt | date: 'medium') : '—' }}</dd></div>
              </dl>
            </mat-card-content>
          </mat-card>

          <mat-card appearance="outlined">
            <mat-card-header><mat-card-title class="!text-lg">History</mat-card-title></mat-card-header>
            <mat-card-content class="!pt-3">
              <ol class="relative border-l border-slate-200 ml-2">
                @for (h of history(); track h.id) {
                  <li class="mb-5 ml-5">
                    <span class="absolute -left-1.5 mt-1.5 h-3 w-3 rounded-full border-2 border-white bg-[var(--mat-sys-primary)]"></span>
                    <p class="text-sm font-medium">{{ describe(h) }}</p>
                    <p class="text-xs text-slate-500">
                      {{ h.changedByName ?? 'CivicAssist AI' }} · {{ h.createdAt | date: 'medium' }}
                    </p>
                    @if (h.note) {
                      <p class="mt-1 text-sm text-slate-700 italic">“{{ h.note }}”</p>
                    }
                  </li>
                }
              </ol>
            </mat-card-content>
          </mat-card>
        </div>

        <!-- Right: staff actions -->
        @if (isStaff()) {
          <div class="flex flex-col gap-6">
            @if (busy()) {
              <mat-progress-bar mode="indeterminate" />
            }

            <app-triage-panel [status]="r.triageStatus" [triage]="triage()" [busy]="busy()" (rerun)="rerunTriage(r)" />

            <mat-card appearance="outlined">
              <mat-card-header><mat-card-title class="!text-lg">Assign</mat-card-title></mat-card-header>
              <mat-card-content class="!pt-3">
                <form [formGroup]="assignForm" (ngSubmit)="assign(r)" class="flex flex-col">
                  <mat-form-field appearance="outline">
                    <mat-label>Staff member</mat-label>
                    <mat-select formControlName="assigneeUserId">
                      @for (s of staff(); track s.id) {
                        <mat-option [value]="s.id">{{ s.fullName }}{{ s.departmentName ? ' · ' + s.departmentName : '' }}</mat-option>
                      }
                    </mat-select>
                  </mat-form-field>
                  <mat-form-field appearance="outline">
                    <mat-label>Note (optional)</mat-label>
                    <input matInput formControlName="note" maxlength="1000" />
                  </mat-form-field>
                  <button mat-flat-button type="submit" [disabled]="busy() || assignForm.invalid || isFinished(r)">Assign</button>
                  @if (isFinished(r)) {
                    <p class="mt-2 text-xs text-slate-500">Resolved or closed requests cannot be reassigned.</p>
                  }
                </form>
              </mat-card-content>
            </mat-card>

            <mat-card appearance="outlined">
              <mat-card-header><mat-card-title class="!text-lg">Update status</mat-card-title></mat-card-header>
              <mat-card-content class="!pt-3">
                @if (nextStatuses().length) {
                  <form [formGroup]="statusForm" (ngSubmit)="updateStatus(r)" class="flex flex-col">
                    <mat-form-field appearance="outline">
                      <mat-label>New status</mat-label>
                      <mat-select formControlName="status">
                        @for (s of nextStatuses(); track s) {
                          <mat-option [value]="s">{{ statusLabels[s] }}</mat-option>
                        }
                      </mat-select>
                    </mat-form-field>
                    <mat-form-field appearance="outline">
                      <mat-label>Note (optional)</mat-label>
                      <input matInput formControlName="note" maxlength="1000" />
                    </mat-form-field>
                    <button mat-flat-button type="submit" [disabled]="busy() || statusForm.invalid">Update</button>
                  </form>
                } @else {
                  <p class="text-sm text-slate-500">This request is closed.</p>
                }
              </mat-card-content>
            </mat-card>

            <mat-card appearance="outlined">
              <mat-card-header><mat-card-title class="!text-lg">Classification</mat-card-title></mat-card-header>
              <mat-card-content class="!pt-3">
                <form [formGroup]="classifyForm" (ngSubmit)="classify(r)" class="flex flex-col">
                  <mat-form-field appearance="outline">
                    <mat-label>Category</mat-label>
                    <mat-select formControlName="categoryId" (selectionChange)="onCategoryChange($event.value)">
                      @for (c of categories(); track c.id) {
                        <mat-option [value]="c.id">{{ c.name }}</mat-option>
                      }
                    </mat-select>
                  </mat-form-field>
                  <mat-form-field appearance="outline">
                    <mat-label>Priority</mat-label>
                    <mat-select formControlName="priority">
                      @for (p of priorities; track p) {
                        <mat-option [value]="p">{{ p }}</mat-option>
                      }
                    </mat-select>
                  </mat-form-field>
                  <mat-form-field appearance="outline">
                    <mat-label>Department</mat-label>
                    <mat-select formControlName="departmentId">
                      @for (d of departments(); track d.id) {
                        <mat-option [value]="d.id">{{ d.name }}</mat-option>
                      }
                    </mat-select>
                  </mat-form-field>
                  <button mat-flat-button type="submit" [disabled]="busy() || classifyForm.invalid">Save classification</button>
                </form>
              </mat-card-content>
            </mat-card>
          </div>
        }
      </div>
    }
  `,
})
export class RequestDetail {
  private readonly api = inject(ApiService);
  private readonly notify = inject(NotifyService);
  private readonly fb = inject(FormBuilder);

  /** Bound from the ':id' route parameter (withComponentInputBinding). */
  readonly id = input.required({ transform: numberAttribute });

  protected readonly isStaff = inject(AuthService).isStaff;
  protected readonly priorities = PRIORITIES;
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly busy = signal(false);

  protected readonly categories = toSignal(this.api.categories$, { initialValue: [] });
  protected readonly departments = toSignal(this.api.departments$, { initialValue: [] });
  protected readonly staff = toSignal(
    this.isStaff() ? this.api.staff() : (of([]) as Observable<StaffUser[]>),
    { initialValue: [] },
  );

  protected readonly detail = rxResource({
    params: () => this.id(),
    stream: ({ params: id }) => this.api.getRequest(id),
  });

  protected readonly request = computed(() => (this.detail.hasValue() ? this.detail.value().request : null));
  protected readonly history = computed(() => (this.detail.hasValue() ? this.detail.value().history : []));
  protected readonly triage = computed(() => (this.detail.hasValue() ? this.detail.value().triage : null));
  private polls = 0;
  protected readonly nextStatuses = computed(() => {
    const r = this.request();
    return r ? NEXT_STATUSES[r.status] : [];
  });

  protected readonly assignForm = this.fb.group({
    assigneeUserId: this.fb.control<number | null>(null, Validators.required),
    note: this.fb.control(''),
  });

  protected readonly statusForm = this.fb.group({
    status: this.fb.control<RequestStatus | null>(null, Validators.required),
    note: this.fb.control(''),
  });

  protected readonly classifyForm = this.fb.group({
    categoryId: this.fb.control<number | null>(null, Validators.required),
    priority: this.fb.control<Priority | null>(null, Validators.required),
    departmentId: this.fb.control<number | null>(null, Validators.required),
  });

  constructor() {
    // While the agent is working, refresh every 3 s (up to ~1 minute) so the result appears on its own.
    effect((onCleanup) => {
      const r = this.request();
      if (r?.triageStatus !== 'Pending' || this.polls >= 20) return;
      const timer = setTimeout(() => {
        this.polls++;
        this.detail.reload();
      }, 3000);
      onCleanup(() => clearTimeout(timer));
    });

    // Whenever a (re)loaded request arrives, sync the forms with its current values.
    effect(() => {
      const r = this.request();
      if (!r) return;
      this.assignForm.reset({ assigneeUserId: r.assignedToUserId, note: '' });
      this.statusForm.reset({ status: null, note: '' });
      this.classifyForm.reset({ categoryId: r.categoryId, priority: r.priority, departmentId: r.departmentId });
    });
  }

  protected isFinished(r: ServiceRequest): boolean {
    return r.status === 'Resolved' || r.status === 'Closed';
  }

  protected onCategoryChange(categoryId: number): void {
    const category = this.categories().find((c) => c.id === categoryId);
    if (category) this.classifyForm.controls.departmentId.setValue(category.defaultDepartmentId);
  }

  protected assign(r: ServiceRequest): void {
    const { assigneeUserId, note } = this.assignForm.getRawValue();
    this.run(this.api.assign(r.id, assigneeUserId!, note), 'Request assigned');
  }

  protected updateStatus(r: ServiceRequest): void {
    const { status, note } = this.statusForm.getRawValue();
    this.run(this.api.updateStatus(r.id, status!, note), 'Status updated');
  }

  protected classify(r: ServiceRequest): void {
    const { categoryId, priority, departmentId } = this.classifyForm.getRawValue();
    this.run(this.api.classify(r.id, { categoryId: categoryId!, priority: priority!, departmentId: departmentId! }), 'Classification saved');
  }

  protected rerunTriage(r: ServiceRequest): void {
    this.polls = 0;
    this.run(this.api.retriage(r.id), 'AI triage started');
  }

  protected triageLabel(status: ServiceRequest['triageStatus']): string {
    return { Pending: 'AI triage in progress', Completed: 'Classified by AI', Manual: 'Classified by staff', Failed: 'Awaiting manual review' }[status];
  }

  protected describe(h: HistoryEntry): string {
    const category = (id: string | null) => this.categories().find((c) => String(c.id) === id)?.name ?? id ?? '—';
    const department = (id: string | null) => this.departments().find((d) => String(d.id) === id)?.name ?? id ?? '—';
    const person = (id: string | null) => this.staff().find((s) => String(s.id) === id)?.fullName ?? 'a staff member';
    const status = (s: string | null) => (s ? (STATUS_LABELS[s as RequestStatus] ?? s) : '—');

    switch (h.action) {
      case 'Created':
        return 'Request submitted';
      case 'Assigned':
        return `Assigned to ${person(h.newValue)}`;
      case 'StatusChanged':
        return `Status changed: ${status(h.oldValue)} → ${status(h.newValue)}`;
      case 'CategoryChanged':
        return `Category: ${category(h.oldValue)} → ${category(h.newValue)}`;
      case 'PriorityChanged':
        return `Priority: ${h.oldValue ?? 'Not set'} → ${h.newValue}`;
      case 'DepartmentChanged':
        return `Department: ${department(h.oldValue)} → ${department(h.newValue)}`;
      case 'TriageFailed':
        return 'AI triage failed: waiting for manual classification';
      case 'TriageRequested':
        return 'AI triage requested again';
      default:
        return h.action;
    }
  }

  protected message(err: unknown): string {
    return problemMessage(err);
  }

  private run(action: Observable<unknown>, successMessage: string): void {
    this.busy.set(true);
    action.subscribe({
      next: () => {
        this.notify.success(successMessage);
        this.busy.set(false);
        this.detail.reload();
      },
      error: (err) => {
        this.notify.error(err);
        this.busy.set(false);
      },
    });
  }
}
