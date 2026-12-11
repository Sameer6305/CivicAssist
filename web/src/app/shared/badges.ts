import { Component, computed, input } from '@angular/core';
import { Priority, RequestStatus } from '../core/models';

const STATUS_STYLES: Record<RequestStatus, string> = {
  Open: 'bg-sky-100 text-sky-800',
  Assigned: 'bg-indigo-100 text-indigo-800',
  InProgress: 'bg-amber-100 text-amber-800',
  Resolved: 'bg-emerald-100 text-emerald-800',
  Closed: 'bg-slate-200 text-slate-700',
};

const PRIORITY_STYLES: Record<Priority, string> = {
  Low: 'bg-slate-100 text-slate-700',
  Medium: 'bg-blue-100 text-blue-800',
  High: 'bg-orange-100 text-orange-800',
  Critical: 'bg-red-600 text-white',
};

export const STATUS_LABELS: Record<RequestStatus, string> = {
  Open: 'Open',
  Assigned: 'Assigned',
  InProgress: 'In progress',
  Resolved: 'Resolved',
  Closed: 'Closed',
};

@Component({
  selector: 'app-status-badge',
  template: `<span class="inline-block rounded-full px-2.5 py-0.5 text-xs font-medium whitespace-nowrap" [class]="style()">{{ label() }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<RequestStatus>();
  protected readonly style = computed(() => STATUS_STYLES[this.status()]);
  protected readonly label = computed(() => STATUS_LABELS[this.status()]);
}

@Component({
  selector: 'app-priority-badge',
  template: `
    @if (priority(); as p) {
      <span class="inline-block rounded-full px-2.5 py-0.5 text-xs font-medium" [class]="style()">{{ p }}</span>
    } @else {
      <span class="text-xs text-slate-400">Not set</span>
    }
  `,
})
export class PriorityBadge {
  readonly priority = input<Priority | null>(null);
  protected readonly style = computed(() => {
    const p = this.priority();
    return p ? PRIORITY_STYLES[p] : '';
  });
}
