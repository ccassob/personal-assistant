import { Component, OnInit } from '@angular/core'
import { FormsModule, NgForm } from '@angular/forms'
import { AuthService } from '@core/services/auth.service'

@Component({
  selector: 'app-change-password',
  imports: [FormsModule],
  template: `
    <div class="container-fluid">
      <div class="row">
        <div class="col-12">
          <div class="page-title-box">
            <h4 class="page-title">Change Password</h4>
          </div>
        </div>
      </div>

      <div class="row">
        <div class="col-md-6 col-lg-4">
          <div class="card">
            <div class="card-body">
              @if (error) {
                <div class="alert alert-danger py-2">{{ error }}</div>
              }
              @if (saved) {
                <div class="alert alert-success py-2">Your password was saved.</div>
              }

              @if (hasPassword === false) {
                <div class="form-text mb-3">Your account signs in with Google. You can also set a password.</div>
              }

              <form #passwordForm="ngForm" (ngSubmit)="save(passwordForm)">
                <input type="email" name="username" [value]="email" autocomplete="username" hidden />

                @if (hasPassword) {
                  <div class="mb-3">
                    <label class="form-label" for="currentPassword">Current password</label>
                    <input type="password" class="form-control" id="currentPassword" name="currentPassword"
                      [(ngModel)]="currentPassword" required autocomplete="current-password" />
                  </div>
                }
                <div class="mb-3">
                  <label class="form-label" for="newPassword">New password <small class="text-muted">(min 8 chars, 1 digit, 1 lowercase)</small></label>
                  <input type="password" class="form-control" id="newPassword" name="newPassword"
                    [(ngModel)]="newPassword" required autocomplete="new-password" />
                </div>
                <div class="mb-3">
                  <label class="form-label" for="confirmPassword">Confirm new password</label>
                  <input type="password" class="form-control" id="confirmPassword" name="confirmPassword"
                    [(ngModel)]="confirmPassword" required autocomplete="new-password" />
                </div>
                <button type="submit" class="btn btn-primary" [disabled]="saving || hasPassword === null || passwordForm.invalid">
                  @if (saving) { Saving... } @else { Save password }
                </button>
              </form>
            </div>
          </div>
        </div>
      </div>
    </div>
  `,
})
export class ChangePassword implements OnInit {
  hasPassword: boolean | null = null
  currentPassword = ''
  newPassword = ''
  confirmPassword = ''
  error = ''
  saved = false
  saving = false

  constructor(private auth: AuthService) {}

  get email() {
    return this.auth.userEmail
  }

  ngOnInit() {
    this.auth.getPasswordStatus().subscribe({
      next: ({ hasPassword }) => (this.hasPassword = hasPassword),
      error: () => (this.error = 'Could not load your account. Reload the page to try again.'),
    })
  }

  save(form: NgForm) {
    this.error = ''
    this.saved = false

    if (this.newPassword !== this.confirmPassword) {
      this.error = 'The new passwords do not match.'
      return
    }

    this.saving = true
    this.auth.changePassword(this.currentPassword, this.newPassword).subscribe({
      next: () => {
        form.resetForm()
        this.hasPassword = true
        this.saved = true
        this.saving = false
      },
      error: (e) => {
        this.error = e?.error?.message ?? 'Could not save the password. Please try again.'
        this.saving = false
      },
    })
  }
}
