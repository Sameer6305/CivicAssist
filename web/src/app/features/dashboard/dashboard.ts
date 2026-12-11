import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { CountItem, RequestStatus } from '../../core/models';
import { problemMessage } from '../../core/notify.service';
import { STATUS_LABELS } from '../../shared/badges';

type Range = 'all' | '30' | '7';

const STATUS_ORDER: RequestStatus[] = ['Open', 'Assigned', 'InProgress', 'Resolved', 'Closed'];
const PRIORITY_ORDER = ['Critical', 'High', 'Medium', 'Low', 'Unset'];
const BAR_COLORS: Record<string, string> = {
  Open: 'bg-sky-500', Assigned: 'bg-indigo-500', InProgress: 'bg-amber-500', Resolved: 'bg-emerald-500', Closed: 'bg-slate-400',
  Critical: 'bg-red-600', High: 'bg-orange-500', Medium: 'bg-blue-500', Low: 'bg-slate-400', Unset: 'bg-slate-300',
};

interface Bar {
  label: string;
  count: number;
  percent: number;
  color: string;
}

@Component({
  selector: 'app-dashboard',
  imports: [DecimalPipe, RouterLink, MatButtonModule, MatButtonToggleModule, MatIconModule, MatProgressBarModule],
  template: `
    <div class="flex flex-wrap items-center justify-between gap-4 mb-6">
      <div>
        <h1 class="text-2xl font-semibold">Dashboard</h1>
        <p class="text-slate-600 text-sm">Service request overview</p>
      </div>
      <mat-button-toggle-group [value]="range()" (change)="range.set($event.value)" hideSingleSelectionIndicator aria-label="Date range">
        <mat-button-toggle value="7">7 days</mat-button-toggle>
        <mat-button-toggle value="30">30 days</mat-button-toggle>
        <mat-button-toggle value="all">All time</mat-button-toggle>
      </mat-button-toggle-group>
    </div>

    <div class="h-1 mb-2">
      @if (stats.isLoading()) {
        <mat-progress-bar mode="indeterminate" />
      }
    </div>

    @if (stats.error(); as err) {
      <div class="rounded-xl border border-red-200 bg-red-50 p-6 text-red-800 mb-6" role="alert">
        {{ message(err) }} <button mat-button (click)="stats.reload()">Retry</button>
      </div>
    }

    @if (stats.hasValue()) {
      @let s = stats.value();
      <div class="grid gap-4 grid-cols-2 lg:grid-cols-4 mb-6">
        <div class="rounded-xl border border-slate-200 bg-white p-5">
          <p class="text-sm text-slate-500">Total requests</p>
          <p class="text-3xl font-semibold mt-1">{{ s.total }}</p>
        </div>
        <div class="rounded-xl border border-slate-200 bg-white p-5">
          <p class="text-sm text-slate-500">Active</p>
          <p class="text-3xl font-semibold mt-1">{{ active() }}</p>
          <p class="text-xs text-slate-500 mt-1">Open, assigned or in progress</p>
        </div>
        <a routerLink="/requests" class="rounded-xl border border-amber-200 bg-amber-50 p-5 hover:bg-amber-100 transition-colors">
          <p class="text-sm text-amber-800">Unassigned &amp; open</p>
          <p class="text-3xl font-semibold mt-1 text-amber-900">{{ s.unassignedOpen }}</p>
          <p class="text-xs text-amber-800 mt-1">Needs an owner</p>
        </a>
        <div class="rounded-xl border border-slate-200 bg-white p-5">
          <p class="text-sm text-slate-500">Avg. time to resolve</p>
          <p class="text-3xl font-semibold mt-1">
            @if (s.avgResolutionHours !== null) { {{ s.avgResolutionHours | number: '1.0-1' }}<span class="text-base font-normal text-slate-500"> h</span> } @else { — }
          </p>
        </div>
      </div>

      <div class="grid gap-4 lg:grid-cols-3">
        @for (panel of panels(); track panel.title) {
          <section class="rounded-xl border border-slate-200 bg-white p-5">
            <h2 class="font-medium mb-4">{{ panel.title }}</h2>
            @for (bar of panel.bars; track bar.label) {
              <div class="mb-3">
                <div class="flex justify-between text-sm mb-1">
                  <span>{{ bar.label }}</span>
                  <span class="text-slate-600 tabular-nums">{{ bar.count }}</span>
                </div>
                <div class="h-2 rounded-full bg-slate-100 overflow-hidden">
                  <div class="h-full rounded-full" [class]="bar.color" [style.width.%]="bar.percent"></div>
                </div>
              </div>
            } @empty {
              <p class="text-sm text-slate-500">No data for this period.</p>
            }
          </section>
        }
      </div>
    }
  `,
})
export class Dashboard {
  private readonly api = inject(ApiService);

  protected readonly range = signal<Range>('all');

  protected readonly stats = rxResource({
    params: () => this.range(),
    stream: ({ params: range }) =>
      this.api.dashboardStats(range === 'all' ? null : new Date(Date.now() - Number(range) * 86_400_000)),
  });

  protected readonly active = computed(() => {
    if (!this.stats.hasValue()) return 0;
    return this.stats
      .value()
      .byStatus.filter((x) => x.key === 'Open' || x.key === 'Assigned' || x.key === 'InProgress')
      .reduce((sum, x) => sum + x.count, 0);
  });

  protected readonly panels = computed(() => {
    if (!this.stats.hasValue()) return [];
    const s = this.stats.value();
    return [
      { title: 'By status', bars: toBars(s.byStatus, STATUS_ORDER, (k) => STATUS_LABELS[k as RequestStatus] ?? k) },
      { title: 'By priority', bars: toBars(s.byPriority, PRIORITY_ORDER) },
      { title: 'By department', bars: toBars([...s.byDepartment].sort((a, b) => b.count - a.count)) },
    ];
  });

  protected message(err: unknown): string {
    return problemMessage(err);
  }
}

function toBars(items: CountItem[], order?: string[], label: (key: string) => string = (k) => k): Bar[] {
  const max = Math.max(1, ...items.map((i) => i.count));
  const sorted = order ? [...items].sort((a, b) => order.indexOf(a.key) - order.indexOf(b.key)) : items;
  return sorted.map((i) => ({
    label: label(i.key),
    count: i.count,
    percent: (i.count / max) * 100,
    color: BAR_COLORS[i.key] ?? 'bg-[var(--mat-sys-primary)]',
  }));
}
