import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { NotifyService } from '../../core/notify.service';

@Component({
  selector: 'app-request-form',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  template: `
    <div class="mx-auto max-w-2xl">
      <h1 class="text-2xl font-semibold mb-1">Report an issue</h1>
      <p class="text-slate-600 mb-6">
        Describe the problem and where it is. Our assistant will route it to the right department.
      </p>

      <mat-card appearance="outlined">
        @if (saving()) {
          <mat-progress-bar mode="indeterminate" />
        }
        <mat-card-content class="!pt-6">
          <form [formGroup]="form" (ngSubmit)="submit()" class="flex flex-col gap-2">
            <mat-form-field appearance="outline">
              <mat-label>Title</mat-label>
              <input matInput formControlName="title" maxlength="200" placeholder="e.g. Streetlight not working" />
              <mat-hint align="end">{{ form.controls.title.value.length }}/200</mat-hint>
              @if (form.controls.title.invalid) {
                <mat-error>Title must be 5–200 characters</mat-error>
              }
            </mat-form-field>

            <mat-form-field appearance="outline">
              <mat-label>Description</mat-label>
              <textarea matInput formControlName="description" rows="5" maxlength="4000"
                placeholder="What is wrong, since when, and how it affects people"></textarea>
              <mat-hint align="end">{{ form.controls.description.value.length }}/4000</mat-hint>
              @if (form.controls.description.invalid) {
                <mat-error>Description must be 10–4000 characters</mat-error>
              }
            </mat-form-field>

            <mat-form-field appearance="outline">
              <mat-label>Location</mat-label>
              <mat-icon matPrefix class="mr-2">place</mat-icon>
              <input matInput formControlName="location" maxlength="300" placeholder="Street, landmark, ward" />
              @if (form.controls.location.invalid) {
                <mat-error>Location must be 3–300 characters</mat-error>
              }
            </mat-form-field>

            <div class="flex justify-end gap-2 mt-2">
              <a mat-button routerLink="/requests">Cancel</a>
              <button mat-flat-button type="submit" [disabled]="saving()">
                <mat-icon>send</mat-icon> Submit request
              </button>
            </div>
          </form>
        </mat-card-content>
      </mat-card>
    </div>
  `,
})
export class RequestForm {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly notify = inject(NotifyService);

  protected readonly saving = signal(false);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    title: ['', [Validators.required, Validators.minLength(5), Validators.maxLength(200)]],
    description: ['', [Validators.required, Validators.minLength(10), Validators.maxLength(4000)]],
    location: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(300)]],
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.api.createRequest(this.form.getRawValue()).subscribe({
      next: (created) => {
        this.notify.success(`Request #${created.id} submitted`);
        this.router.navigate(['/requests', created.id]);
      },
      error: (err) => {
        this.notify.error(err);
        this.saving.set(false);
      },
    });
  }
}
