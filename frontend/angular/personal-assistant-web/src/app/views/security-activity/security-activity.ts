import { DatePipe } from '@angular/common'
import { Component, OnInit } from '@angular/core'
import { RouterLink } from '@angular/router'
import { AuthService, SecurityEvent } from '@core/services/auth.service'

const EVENT_TYPES: Record<string, { label: string; badge: string }> = {
  'sign-in-password': { label: 'Sign-in with password', badge: 'bg-success' },
  'sign-in-google': { label: 'Sign-in with Google', badge: 'bg-success' },
  'sign-in-failed': { label: 'Failed sign-in', badge: 'bg-warning' },
  'account-locked': { label: 'Account locked', badge: 'bg-danger' },
  'password-changed': { label: 'Password changed', badge: 'bg-primary' },
  'password-change-failed': { label: 'Failed password change', badge: 'bg-warning' },
}

@Component({
  selector: 'app-security-activity',
  imports: [DatePipe, RouterLink],
  template: `
    <div class="container-fluid">
      <div class="row">
        <div class="col-12">
          <div class="page-title-box d-flex align-items-center justify-content-between">
            <h4 class="page-title">Security Activity</h4>
            <button class="btn btn-sm btn-outline-secondary" (click)="load()" [disabled]="loading">Refresh</button>
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-body">
          <p class="text-muted">
            {{ total }} events, newest first. To get alerts for lockouts, password changes and new browsers, enable notifications in
            <a routerLink="/settings">Settings</a>.
          </p>

          @if (failed) {
            <div class="alert alert-danger py-2">Could not load the activity. Try Refresh.</div>
          }

          <div class="table-responsive">
            <table class="table table-hover align-middle mb-0">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>User</th>
                  <th>Email</th>
                  <th>Event</th>
                  <th>IP address</th>
                  <th>Browser</th>
                </tr>
              </thead>
              <tbody>
                @for (e of events; track e.id) {
                  <tr>
                    <td class="text-nowrap">{{ e.occurredAt | date:'MMM d, y, h:mm a' }}</td>
                    <td>{{ e.userName ?? '-' }}</td>
                    <td>{{ e.email ?? '-' }}</td>
                    <td><span class="badge" [class]="badge(e.type)">{{ label(e.type) }}</span></td>
                    <td>{{ e.ipAddress ?? '-' }}</td>
                    <td class="small text-muted text-break">{{ e.userAgent ?? '-' }}</td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="6" class="text-center text-muted py-4">
                      @if (loading) { Loading... } @else { No activity recorded yet. }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>

          @if (totalPages > 1) {
            <div class="d-flex align-items-center justify-content-between mt-3">
              <small class="text-muted">Page {{ page }} of {{ totalPages }}</small>
              <div class="btn-group">
                <button class="btn btn-sm btn-outline-secondary" (click)="goTo(page - 1)" [disabled]="loading || page <= 1">Previous</button>
                <button class="btn btn-sm btn-outline-secondary" (click)="goTo(page + 1)" [disabled]="loading || page >= totalPages">Next</button>
              </div>
            </div>
          }
        </div>
      </div>
    </div>
  `,
})
export class SecurityActivity implements OnInit {
  events: SecurityEvent[] = []
  page = 1
  total = 0
  totalPages = 1
  loading = false
  failed = false

  constructor(private auth: AuthService) {}

  ngOnInit() {
    this.load()
  }

  load() {
    this.loading = true
    this.failed = false
    this.auth.getSecurityEvents(this.page).subscribe({
      next: (result) => {
        this.events = result.items
        this.page = result.page
        this.total = result.total
        this.totalPages = result.totalPages
        this.loading = false
      },
      error: () => {
        this.failed = true
        this.loading = false
      },
    })
  }

  goTo(page: number) {
    this.page = page
    this.load()
  }

  label(type: string) {
    return EVENT_TYPES[type]?.label ?? type
  }

  badge(type: string) {
    return EVENT_TYPES[type]?.badge ?? 'bg-secondary'
  }
}
