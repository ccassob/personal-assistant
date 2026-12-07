import { HttpClient, HttpErrorResponse } from '@angular/common/http'
import { inject, Injectable, signal } from '@angular/core'
import { Subscription, throwError, TimeoutError, timer } from 'rxjs'
import { retry, timeout } from 'rxjs/operators'
import { API_BASE } from '../../constants'

const CHECK_TIMEOUT_MS = 4_000
const ATTEMPT_TIMEOUT_MS = 45_000
const RETRY_DELAY_MS = 3_000
const GIVE_UP_AFTER_MS = 120_000
const ASLEEP_STATUSES = [0, 502, 503, 504]

/** Checks the scaled-to-zero API and paused database before the first view loads, and waits for them to wake. */
@Injectable({ providedIn: 'root' })
export class WakeUpService {
  private http = inject(HttpClient)
  private attempt?: Subscription

  readonly state = signal<'checking' | 'asleep' | 'waking' | 'ready' | 'failed'>('checking')

  check() {
    this.attempt?.unsubscribe()
    this.state.set('checking')

    this.attempt = this.ping()
      .pipe(timeout(CHECK_TIMEOUT_MS))
      .subscribe({
        next: () => this.state.set('ready'),
        error: (error) => this.settle(error, 'asleep'),
      })
  }

  wake() {
    this.attempt?.unsubscribe()
    this.state.set('waking')
    const deadline = Date.now() + GIVE_UP_AFTER_MS

    this.attempt = this.ping()
      .pipe(
        timeout(ATTEMPT_TIMEOUT_MS),
        retry({
          delay: (error) => {
            if (this.isAsleep(error) && Date.now() < deadline) {
              return timer(RETRY_DELAY_MS)
            }
            return throwError(() => error)
          },
        }),
      )
      .subscribe({
        next: () => this.state.set('ready'),
        error: (error) => this.settle(error, 'failed'),
      })
  }

  skip() {
    this.attempt?.unsubscribe()
    this.state.set('ready')
  }

  private ping() {
    // ngsw-bypass: the service worker must not answer this one.
    return this.http.get(`${API_BASE}/api/health/ready?ngsw-bypass=true`, { responseType: 'text' })
  }

  private settle(error: unknown, whenAsleep: 'asleep' | 'failed') {
    // Any other answer means the server is awake; let the app report its own errors.
    if (this.isAsleep(error)) {
      this.state.set(whenAsleep)
    } else {
      this.state.set('ready')
    }
  }

  private isAsleep(error: unknown): boolean {
    if (error instanceof TimeoutError) {
      return true
    }
    return error instanceof HttpErrorResponse && ASLEEP_STATUSES.includes(error.status)
  }
}
