import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { problemMessage } from '../../core/notify.service';

const DEMO_ACCOUNTS = [
  { label: 'Citizen (Asha)', email: 'asha@citizen.local' },
  { label: 'Citizen (Rahul)', email: 'rahul@citizen.local' },
  { label: 'Staff (Admin)', email: 'admin@city.local' },
  { label: 'Staff (Public Works)', email: 'works@city.local' },
];

@Component({
  selector: 'app-login',
  imports: [
    ReactiveFormsModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  template: `
    <div class="min-h-full flex items-center justify-center p-4 bg-gradient-to-br from-sky-50 to-indigo-100">
      <mat-card class="w-full max-w-md" appearance="outlined">
        @if (loading()) {
          <mat-progress-bar mode="indeterminate" />
        }
        <mat-card-header class="!pt-6">
          <mat-icon mat-card-avatar class="!text-[var(--mat-sys-primary)] !text-4xl !w-10 !h-10">account_balance</mat-icon>
          <mat-card-title>CivicAssist</mat-card-title>
          <mat-card-subtitle>Sign in to the city service portal</mat-card-subtitle>
        </mat-card-header>

        <mat-card-content class="!pt-4">
          <form [formGroup]="form" (ngSubmit)="submit()" class="flex flex-col gap-2">
            <mat-form-field appearance="outline">
              <mat-label>Email</mat-label>
              <input matInput type="email" formControlName="email" autocomplete="username" />
              @if (form.controls.email.hasError('email')) {
                <mat-error>Enter a valid email address</mat-error>
              }
            </mat-form-field>

            <mat-form-field appearance="outline">
              <mat-label>Password</mat-label>
              <input matInput type="password" formControlName="password" autocomplete="current-password" />
            </mat-form-field>

            @if (error()) {
              <p class="text-sm text-red-700 -mt-2 mb-2" role="alert">{{ error() }}</p>
            }

            <button mat-flat-button type="submit" [disabled]="loading()">Sign in</button>
          </form>

          <div class="mt-6 border-t pt-4">
            <p class="text-xs text-slate-500 mb-2">Demo accounts (password <code>Passw0rd!</code>)</p>
            <div class="flex flex-wrap gap-2">
              @for (a of demoAccounts; track a.email) {
                <button mat-stroked-button type="button" (click)="useDemo(a.email)" class="!text-xs">{{ a.label }}</button>
              }
            </div>
          </div>
        </mat-card-content>
      </mat-card>
    </div>
  `,
  host: { class: 'block h-full' },
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly demoAccounts = DEMO_ACCOUNTS;
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  protected useDemo(email: string): void {
    this.form.setValue({ email, password: 'Passw0rd!' });
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    const { email, password } = this.form.getRawValue();
    this.auth.login(email, password).subscribe({
      next: () => this.router.navigateByUrl(this.auth.homeUrl()),
      error: (err) => {
        this.error.set(problemMessage(err));
        this.loading.set(false);
      },
    });
  }
}
