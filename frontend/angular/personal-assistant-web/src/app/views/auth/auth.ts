import { Component, CUSTOM_ELEMENTS_SCHEMA, ElementRef, NgZone, OnInit, ViewChild } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { ActivatedRoute, Router } from '@angular/router'
import { HttpErrorResponse } from '@angular/common/http'
import { TimeoutError } from 'rxjs'
import { AuthService } from '@core/services/auth.service'
import { GoogleIdentityService } from '@core/services/google-identity.service'

const COLD_START_MESSAGE = 'The server is waking up after a period of inactivity. Please wait a moment and try again.'

@Component({
  selector: 'app-auth',
  standalone: true,
  imports: [FormsModule],
  schemas: [CUSTOM_ELEMENTS_SCHEMA],
  template: `
    <div class="auth-wrapper">
      <div class="auth-card">
        <div class="text-center mb-4">
          <iconify-icon icon="tabler:wallet" width="40" class="text-primary"></iconify-icon>
          <h4 class="mt-2 mb-0">Personal Assistant</h4>
        </div>

        @if (registrationEnabled) {
          <div class="d-flex mb-4 border-bottom">
            <button class="flex-fill btn btn-link text-decoration-none pb-2 fw-semibold"
              [class.border-bottom]="mode === 'login'"
              [class.border-primary]="mode === 'login'"
              [class.border-2]="mode === 'login'"
              (click)="mode = 'login'; error = ''">
              Login
            </button>
            <button class="flex-fill btn btn-link text-decoration-none pb-2 fw-semibold"
              [class.border-bottom]="mode === 'register'"
              [class.border-primary]="mode === 'register'"
              [class.border-2]="mode === 'register'"
              (click)="mode = 'register'; error = ''">
              Register
            </button>
          </div>
        }

        @if (sessionExpired && !error) {
          <div class="alert alert-warning py-2">Your session expired. Please sign in again.</div>
        }

        @if (error) {
          <div class="alert alert-danger py-2">
            {{ error }}
            @if (mode === 'login') {
              <div class="small mt-1">After 5 failed attempts, wait 15 minutes or sign in with Google.</div>
            }
          </div>
        }

        @if (mode === 'login') {
          <form (ngSubmit)="login()">
            <div class="mb-3">
              <label class="form-label">Email</label>
              <input type="email" class="form-control" [(ngModel)]="email" name="email" required autocomplete="email" />
            </div>
            <div class="mb-3">
              <label class="form-label">Password</label>
              <input type="password" class="form-control" [(ngModel)]="password" name="password" required autocomplete="current-password" />
            </div>
            <button type="submit" class="btn btn-primary w-100" [disabled]="loading">
              @if (loading) { Signing in... } @else { Sign in }
            </button>
          </form>
        }

        @if (mode === 'register') {
          <form (ngSubmit)="register()">
            <div class="mb-3">
              <label class="form-label">Display Name</label>
              <input type="text" class="form-control" [(ngModel)]="displayName" name="displayName" required />
            </div>
            <div class="mb-3">
              <label class="form-label">Email</label>
              <input type="email" class="form-control" [(ngModel)]="email" name="email" required autocomplete="email" />
            </div>
            <div class="mb-3">
              <label class="form-label">Password <small class="text-muted">(min 8 chars, 1 digit)</small></label>
              <input type="password" class="form-control" [(ngModel)]="password" name="password" required autocomplete="new-password" />
            </div>
            <button type="submit" class="btn btn-primary w-100" [disabled]="loading">
              @if (loading) { Creating account... } @else { Create account }
            </button>
          </form>
        }

        <div [hidden]="!googleEnabled">
          <div class="text-center text-muted small my-3">or</div>
          <div #googleButton class="d-flex justify-content-center"></div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .auth-wrapper {
      min-height: 100vh;
      display: flex;
      align-items: center;
      justify-content: center;
      background: var(--bs-body-bg);
    }
    .auth-card {
      width: 100%;
      max-width: 400px;
      padding: 2rem;
      background: var(--bs-card-bg, var(--bs-body-bg));
      border: 1px solid var(--bs-border-color);
      border-radius: 0.5rem;
      box-shadow: 0 4px 24px rgba(0,0,0,.08);
    }
  `],
})
export class Auth implements OnInit {
  @ViewChild('googleButton', { static: true }) googleButton!: ElementRef<HTMLElement>

  googleEnabled = false
  registrationEnabled = false
  sessionExpired = false
  mode: 'login' | 'register' = 'login'
  email = ''
  password = ''
  displayName = ''
  error = ''
  loading = false

  constructor(
    private auth: AuthService,
    private router: Router,
    private google: GoogleIdentityService,
    private zone: NgZone,
    private route: ActivatedRoute,
  ) {}

  ngOnInit() {
    this.sessionExpired = this.route.snapshot.queryParamMap.has('expired')
    this.auth.getLoginConfig().subscribe({
      next: ({ clientId, registrationEnabled }) => {
        this.registrationEnabled = registrationEnabled
        if (clientId) {
          this.showGoogleButton(clientId)
        }
      },
      // Google sign-in is optional: without it the password form keeps working.
      error: () => (this.googleEnabled = false),
    })
  }

  private async showGoogleButton(clientId: string) {
    try {
      await this.google.renderButton(this.googleButton.nativeElement, clientId, (credential) => {
        this.zone.run(() => this.loginWithGoogle(credential))
      })
      this.googleEnabled = true
    } catch {
      this.googleEnabled = false
    }
  }

  private loginWithGoogle(credential: string) {
    this.loading = true
    this.error = ''
    this.auth.loginWithGoogle(credential).subscribe({
      next: () => this.router.navigate(['/dashboard']),
      error: (e) => {
        if (this.isLikelyColdStart(e)) {
          this.error = COLD_START_MESSAGE
        } else {
          this.error = e?.error?.message ?? 'Google sign-in failed.'
        }
        this.loading = false
      },
    })
  }

  private isLikelyColdStart(e: unknown): boolean {
    if (e instanceof TimeoutError) return true
    if (e instanceof HttpErrorResponse) {
      return e.status === 0 || e.status === 502 || e.status === 503 || e.status === 504
    }
    return false
  }

  login() {
    this.loading = true
    this.error = ''
    this.auth.login(this.email, this.password).subscribe({
      next: () => this.router.navigate(['/dashboard']),
      error: (e) => {
        this.error = this.isLikelyColdStart(e) ? COLD_START_MESSAGE : (e?.error?.message ?? 'Invalid email or password.')
        this.loading = false
      },
    })
  }

  register() {
    this.loading = true
    this.error = ''
    this.auth.register(this.email, this.password, this.displayName).subscribe({
      next: () => this.router.navigate(['/dashboard']),
      error: (e) => {
        this.error = this.isLikelyColdStart(e) ? COLD_START_MESSAGE : (e?.error?.message ?? 'Registration failed. Check your details and try again.')
        this.loading = false
      },
    })
  }
}
