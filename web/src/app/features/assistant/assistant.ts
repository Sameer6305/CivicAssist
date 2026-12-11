import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { AskResponse, Citation } from '../../core/models';
import { problemMessage } from '../../core/notify.service';

type Part = { text: string } | { marker: number };

interface ChatMessage {
  id: number;
  role: 'user' | 'assistant';
  text: string;
  parts?: Part[];
  response?: AskResponse;
  error?: boolean;
}

const SUGGESTIONS = [
  'How long does it take to fix a streetlight?',
  'What documents do I need to renew my shop licence?',
  'When is wet garbage collected?',
  'Which potholes are treated as high priority?',
];

/** Splits "Fixed in 72 hours [1][2]." into text and citation-marker parts. */
export function splitCitations(answer: string): Part[] {
  const parts: Part[] = [];
  let last = 0;
  for (const m of answer.matchAll(/\[(\d+)\]/g)) {
    if (m.index! > last) parts.push({ text: answer.slice(last, m.index) });
    parts.push({ marker: Number(m[1]) });
    last = m.index! + m[0].length;
  }
  if (last < answer.length) parts.push({ text: answer.slice(last) });
  return parts;
}

@Component({
  selector: 'app-assistant',
  imports: [
    FormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
  ],
  template: `
    <div class="mx-auto max-w-3xl flex flex-col h-[calc(100vh-7rem)]">
      <div class="mb-4">
        <h1 class="text-2xl font-semibold">Policy assistant</h1>
        <p class="text-slate-600 text-sm">Answers come only from the city's published policy documents, with sources.</p>
      </div>

      <div #scroller class="flex-1 overflow-y-auto rounded-xl border border-slate-200 bg-white p-4 space-y-4">
        @if (messages().length === 0) {
          <div class="h-full flex flex-col items-center justify-center text-center gap-4 text-slate-500">
            <mat-icon class="!text-5xl !w-12 !h-12 text-[var(--mat-sys-primary)]">forum</mat-icon>
            <p>Ask about service times, fees, permits or collection schedules.</p>
            <div class="flex flex-wrap justify-center gap-2">
              @for (s of suggestions; track s) {
                <button mat-stroked-button (click)="send(s)" class="!text-xs">{{ s }}</button>
              }
            </div>
          </div>
        }

        @for (m of messages(); track m.id) {
          @if (m.role === 'user') {
            <div class="flex justify-end">
              <div class="max-w-[80%] rounded-2xl rounded-br-sm bg-[var(--mat-sys-primary)] text-[var(--mat-sys-on-primary)] px-4 py-2">
                {{ m.text }}
              </div>
            </div>
          } @else {
            <div class="flex gap-3">
              <mat-icon class="shrink-0 mt-1 text-[var(--mat-sys-primary)]">smart_toy</mat-icon>
              <div class="max-w-[85%] rounded-2xl rounded-tl-sm px-4 py-3"
                   [class]="m.error ? 'bg-red-50 text-red-800' : m.response?.found === false ? 'bg-amber-50 text-amber-900' : 'bg-slate-100'">
                <p class="whitespace-pre-line leading-relaxed">
                  @for (part of m.parts ?? [{ text: m.text }]; track $index) {
                    @if ('marker' in part) {
                      <button type="button" class="mx-0.5 rounded bg-[var(--mat-sys-primary-container)] px-1.5 text-xs font-semibold text-[var(--mat-sys-on-primary-container)] align-super"
                        [matTooltip]="tooltip(m.response, part.marker)">{{ part.marker }}</button>
                    } @else {{{ part.text }}}
                  }
                </p>

                @if (m.response?.found === false) {
                  <a mat-button routerLink="/requests/new" class="!mt-2 !-ml-2" [class.hidden]="isStaff()">
                    <mat-icon>add</mat-icon> Submit a service request
                  </a>
                }

                @if (m.response?.citations?.length) {
                  <div class="mt-3 border-t border-slate-200 pt-2">
                    <p class="text-xs font-medium text-slate-500 mb-1">Sources</p>
                    <ul class="space-y-1">
                      @for (c of m.response!.citations; track c.marker) {
                        <li class="text-xs text-slate-600">
                          <span class="font-semibold">[{{ c.marker }}]</span>
                          {{ c.filename }}, page {{ c.page }}
                          <span class="text-slate-400">· relevance {{ (c.score * 100).toFixed(0) }}%</span>
                        </li>
                      }
                    </ul>
                  </div>
                }

                @if (m.response?.mode === 'extractive') {
                  <p class="mt-2 text-xs text-slate-500 italic">Showing matching passages: no language model is configured.</p>
                }
              </div>
            </div>
          }
        }

        @if (thinking()) {
          <div class="flex items-center gap-3 text-slate-500">
            <mat-spinner diameter="20" />
            <span class="text-sm">Searching policy documents…</span>
          </div>
        }
      </div>

      <form (ngSubmit)="send(question)" class="mt-3 flex gap-2 items-start">
        <mat-form-field appearance="outline" class="flex-1" subscriptSizing="dynamic">
          <mat-label>Ask a question</mat-label>
          <input matInput name="question" [(ngModel)]="question" maxlength="1000" autocomplete="off" [disabled]="thinking()" />
        </mat-form-field>
        <button mat-flat-button type="submit" class="!h-14" [disabled]="thinking() || question.trim().length < 3">
          <mat-icon>send</mat-icon> Ask
        </button>
      </form>
    </div>
  `,
})
export class Assistant {
  private readonly api = inject(ApiService);
  private readonly scroller = viewChild.required<ElementRef<HTMLElement>>('scroller');

  protected readonly isStaff = inject(AuthService).isStaff;
  protected readonly suggestions = SUGGESTIONS;
  protected readonly messages = signal<ChatMessage[]>([]);
  protected readonly thinking = signal(false);
  protected question = '';
  private nextId = 1;

  protected send(text: string): void {
    const question = text.trim();
    if (question.length < 3 || this.thinking()) return;

    this.push({ role: 'user', text: question });
    this.question = '';
    this.thinking.set(true);

    this.api.ask(question).subscribe({
      next: (response) =>
        this.push({ role: 'assistant', text: response.answer, parts: splitCitations(response.answer), response }),
      error: (err) => this.push({ role: 'assistant', text: problemMessage(err), error: true }),
      complete: () => this.thinking.set(false),
    });
  }

  protected tooltip(response: AskResponse | undefined, marker: number): string {
    const c: Citation | undefined = response?.citations.find((x) => x.marker === marker);
    return c ? `${c.filename}, p. ${c.page}: ${c.snippet}` : '';
  }

  private push(message: Omit<ChatMessage, 'id'>): void {
    if (message.error) this.thinking.set(false);
    this.messages.update((list) => [...list, { ...message, id: this.nextId++ }]);
    setTimeout(() => {
      const el = this.scroller().nativeElement;
      el.scrollTop = el.scrollHeight;
    });
  }
}
