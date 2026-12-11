import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { ApiService } from '../../core/api.service';
import { NotifyService, problemMessage } from '../../core/notify.service';

@Component({
  selector: 'app-documents',
  imports: [DatePipe, MatButtonModule, MatIconModule, MatProgressBarModule, MatTableModule],
  template: `
    <div class="flex flex-wrap items-center justify-between gap-4 mb-4">
      <div>
        <h1 class="text-2xl font-semibold">Policy documents</h1>
        <p class="text-slate-600 text-sm">PDFs the assistant answers from. Text-based PDFs only, up to 20 MB.</p>
      </div>
      <input #picker type="file" accept="application/pdf,.pdf" class="hidden" (change)="upload(picker)" />
      <button mat-flat-button (click)="picker.click()" [disabled]="uploading()">
        <mat-icon>upload_file</mat-icon> Upload PDF
      </button>
    </div>

    <div class="rounded-xl border border-slate-200 bg-white overflow-hidden">
      <div class="h-1">
        @if (uploading() || docs.isLoading()) {
          <mat-progress-bar mode="indeterminate" />
        }
      </div>
      @if (uploading()) {
        <p class="px-4 pt-3 text-sm text-slate-600">Extracting text, chunking and embedding… this can take a few seconds.</p>
      }
      @if (docs.error(); as err) {
        <div class="p-6 text-red-700" role="alert">{{ message(err) }} <button mat-button (click)="docs.reload()">Retry</button></div>
      }

      <table mat-table [dataSource]="docs.hasValue() ? docs.value() : []" class="w-full">
        <ng-container matColumnDef="filename">
          <th mat-header-cell *matHeaderCellDef>File</th>
          <td mat-cell *matCellDef="let d">
            <div class="flex items-center gap-2"><mat-icon class="text-red-600">picture_as_pdf</mat-icon>{{ d.filename }}</div>
          </td>
        </ng-container>
        <ng-container matColumnDef="pages">
          <th mat-header-cell *matHeaderCellDef>Pages</th>
          <td mat-cell *matCellDef="let d">{{ d.pages }}</td>
        </ng-container>
        <ng-container matColumnDef="chunks">
          <th mat-header-cell *matHeaderCellDef>Chunks</th>
          <td mat-cell *matCellDef="let d">{{ d.chunks }}</td>
        </ng-container>
        <ng-container matColumnDef="uploadedAt">
          <th mat-header-cell *matHeaderCellDef>Uploaded</th>
          <td mat-cell *matCellDef="let d">{{ d.uploadedAt | date: 'medium' }}</td>
        </ng-container>

        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let d; columns: columns"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="p-8 text-center text-slate-500" [attr.colspan]="columns.length">
            @if (!docs.isLoading()) { No documents yet. Upload a policy PDF to enable the assistant. }
          </td>
        </tr>
      </table>
    </div>
  `,
})
export class Documents {
  private readonly api = inject(ApiService);
  private readonly notify = inject(NotifyService);

  protected readonly columns = ['filename', 'pages', 'chunks', 'uploadedAt'];
  protected readonly uploading = signal(false);
  protected readonly docs = rxResource({ stream: () => this.api.documents() });

  protected upload(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = ''; // allow re-selecting the same file
    if (!file) return;
    if (file.size > 20 * 1024 * 1024) {
      this.notify.errorText('PDF must be 20 MB or smaller.');
      return;
    }

    this.uploading.set(true);
    this.api.uploadDocument(file).subscribe({
      next: (doc) => {
        this.notify.success(
          doc.duplicate ? `${doc.filename} was already uploaded` : `${doc.filename}: ${doc.chunks} chunks indexed`,
        );
        this.uploading.set(false);
        this.docs.reload();
      },
      error: (err) => {
        this.notify.error(err);
        this.uploading.set(false);
      },
    });
  }

  protected message(err: unknown): string {
    return problemMessage(err);
  }
}
