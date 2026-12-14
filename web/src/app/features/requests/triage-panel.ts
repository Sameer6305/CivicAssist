import { DecimalPipe, JsonPipe } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TriageResult, TriageStatus } from '../../core/models';
import { PriorityBadge } from '../../shared/badges';

/** Staff-only card showing what the AI triage agent decided, why, and which tools it used. */
@Component({
  selector: 'app-triage-panel',
  imports: [DecimalPipe, JsonPipe, MatButtonModule, MatCardModule, MatExpansionModule, MatIconModule, MatProgressSpinnerModule, PriorityBadge],
  template: `
    <mat-card appearance="outlined">
      <mat-card-header>
        <mat-icon mat-card-avatar class="text-[var(--mat-sys-primary)]">smart_toy</mat-icon>
        <mat-card-title class="!text-lg">AI triage</mat-card-title>
        <mat-card-subtitle>{{ subtitle() }}</mat-card-subtitle>
      </mat-card-header>
      <mat-card-content class="!pt-3 text-sm">
        @switch (status()) {
          @case ('Pending') {
            <div class="flex items-center gap-3 text-slate-600">
              <mat-spinner diameter="20" /> The agent is classifying this request…
            </div>
          }
          @case ('Failed') {
            <div class="rounded-lg bg-amber-50 p-3 text-amber-900">
              <p class="font-medium">AI triage could not run.</p>
              <p class="mt-1">Classify this request manually below, or try the agent again.</p>
              @if (triage()?.error; as error) {
                <p class="mt-2 text-xs text-amber-800 break-words">{{ error }}</p>
              }
            </div>
          }
        }

        @if (triage(); as t) {
          @if (t.succeeded) {
            <dl class="grid grid-cols-3 gap-2 mb-3">
              <div><dt class="text-xs text-slate-500">Category</dt><dd>{{ t.categoryName }}</dd></div>
              <div><dt class="text-xs text-slate-500">Priority</dt><dd><app-priority-badge [priority]="t.priority" /></dd></div>
              <div><dt class="text-xs text-slate-500">Department</dt><dd>{{ t.departmentName }}</dd></div>
            </dl>

            @if (t.confidence !== null) {
              <div class="mb-3">
                <div class="flex justify-between text-xs text-slate-500 mb-1">
                  <span>Confidence</span><span>{{ t.confidence * 100 | number: '1.0-0' }}%</span>
                </div>
                <div class="h-1.5 rounded-full bg-slate-100 overflow-hidden">
                  <div class="h-full rounded-full" [class]="t.confidence >= 0.7 ? 'bg-emerald-500' : t.confidence >= 0.4 ? 'bg-amber-500' : 'bg-red-500'"
                       [style.width.%]="t.confidence * 100"></div>
                </div>
              </div>
            }

            @if (t.reasoning) {
              <p class="text-slate-700 mb-3">{{ t.reasoning }}</p>
            }

            @if (t.wasOverridden) {
              <div class="rounded-lg bg-orange-50 p-3 text-orange-900 mb-3 flex gap-2">
                <mat-icon class="!text-lg shrink-0">gavel</mat-icon>
                <div><p class="font-medium">Corrected by validation rules</p><p class="text-xs mt-0.5">{{ t.overrideReason }}</p></div>
              </div>
            }

            @if (t.toolTrace.length) {
              <mat-expansion-panel class="!shadow-none !border !border-slate-200 !rounded-lg">
                <mat-expansion-panel-header>
                  <mat-panel-title class="!text-sm">Agent steps ({{ t.toolTrace.length }})</mat-panel-title>
                </mat-expansion-panel-header>
                <ol class="space-y-2 text-xs">
                  @for (step of t.toolTrace; track $index) {
                    <li>
                      <code class="font-semibold">{{ step.tool }}</code>
                      <span class="text-slate-500">({{ step.arguments | json }})</span>
                      <p class="text-slate-600 break-words mt-0.5">→ {{ step.result }}</p>
                    </li>
                  }
                </ol>
              </mat-expansion-panel>
            }

            <p class="mt-3 text-xs text-slate-400">
              {{ t.model }} · {{ t.iterations }} step{{ t.iterations === 1 ? '' : 's' }} · {{ t.durationMs / 1000 | number: '1.1-1' }} s
            </p>
          }
        }

        @if (status() !== 'Pending') {
          <button mat-stroked-button class="!mt-3" (click)="rerun.emit()" [disabled]="busy()">
            <mat-icon>refresh</mat-icon> {{ status() === 'Failed' ? 'Try AI triage again' : 'Re-run AI triage' }}
          </button>
        }
      </mat-card-content>
    </mat-card>
  `,
})
export class TriagePanel {
  readonly status = input.required<TriageStatus>();
  readonly triage = input<TriageResult | null>(null);
  readonly busy = input(false);
  readonly rerun = output<void>();

  protected readonly subtitle = computed(() => {
    switch (this.status()) {
      case 'Pending':
        return 'In progress';
      case 'Completed':
        return 'Classified by the agent';
      case 'Manual':
        return 'Classified by staff';
      case 'Failed':
        return 'Needs manual classification';
    }
  });
}
