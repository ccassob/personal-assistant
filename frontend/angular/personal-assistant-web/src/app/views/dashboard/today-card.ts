import { DatePipe, DecimalPipe } from '@angular/common'
import { Component, CUSTOM_ELEMENTS_SCHEMA, OnInit } from '@angular/core'
import { RouterLink } from '@angular/router'
import { AppSettingsService } from '../../core/services/api/app-settings.service'
import { DashboardService, DashboardToday } from '../../core/services/api/dashboard.service'
import { Readiness, READINESS_LEVELS, WorkoutService } from '../../core/services/api/workout.service'

interface TodayRow {
  label: string
  detail: string
  date: string | null
  overdue: boolean
}

interface TodaySection {
  title: string
  icon: string
  link: string
  total: number
  rows: TodayRow[]
}

@Component({
  selector: 'app-today-card',
  imports: [RouterLink, DatePipe],
  providers: [DecimalPipe],
  schemas: [CUSTOM_ELEMENTS_SCHEMA],
  template: `
    <div class="card mb-3">
      <div class="card-header"><h5 class="card-title mb-0">Today</h5></div>
      <div class="card-body">
        @if (readiness) {
          <a routerLink="/workouts" class="d-flex align-items-center gap-2 mb-3 text-reset">
            <span class="badge fs-6" [style.background-color]="levels[readiness.level].color">{{ readiness.score ?? '—' }}</span>
            <span><strong>Entrenamiento:</strong> {{ levels[readiness.level].label }}</span>
          </a>
        }
        @if (loading) {
          <p class="text-muted text-center mb-0">Loading...</p>
        } @else if (failed) {
          <div class="text-center">
            <p class="text-muted mb-2">Could not load today's items.</p>
            <button class="btn btn-sm btn-outline-secondary" (click)="load()">Retry</button>
          </div>
        } @else if (!sections.length) {
          <p class="text-muted text-center mb-0">Nothing pending. You are up to date.</p>
        } @else {
          <div class="row g-3">
            @for (section of sections; track section.title) {
              <div class="col-md-6 col-xl-3">
                <a [routerLink]="section.link" class="d-flex align-items-center gap-2 fw-semibold mb-2 text-reset">
                  <iconify-icon [attr.icon]="section.icon" width="18"></iconify-icon>
                  {{ section.title }}
                  <span class="badge bg-secondary">{{ section.total }}</span>
                </a>
                <ul class="list-unstyled mb-0">
                  @for (row of section.rows; track $index) {
                    <li class="d-flex justify-content-between align-items-start gap-2 mb-2">
                      <div>
                        <div>{{ row.label }}</div>
                        <small class="text-muted">
                          @if (row.date) { {{ row.date | date:'MMM d' }} }
                          {{ row.detail }}
                        </small>
                      </div>
                      @if (row.overdue) {
                        <span class="badge" [style.background-color]="pastColor">Overdue</span>
                      } @else if (row.date === today) {
                        <span class="badge" [style.background-color]="todayColor">Today</span>
                      }
                    </li>
                  }
                </ul>
                @if (section.total > section.rows.length) {
                  <a [routerLink]="section.link" class="small">+{{ section.total - section.rows.length }} more</a>
                }
              </div>
            }
          </div>
        }
      </div>
    </div>
  `,
})
export class TodayCard implements OnInit {
  readonly today = localDate(new Date())
  readonly levels = READINESS_LEVELS
  readiness: Readiness | null = null
  sections: TodaySection[] = []
  loading = true
  failed = false
  pastColor = '#6c757d'
  todayColor = '#0d6efd'

  constructor(
    private dashboard: DashboardService,
    private settings: AppSettingsService,
    private decimal: DecimalPipe,
    private workouts: WorkoutService,
  ) {}

  ngOnInit() {
    this.settings.get().subscribe(s => {
      this.pastColor = s.pastColor
      this.todayColor = s.todayColor
    })
    this.workouts.getReadiness(this.today).subscribe(r => this.readiness = r)
    this.load()
  }

  load() {
    this.loading = true
    this.failed = false
    this.dashboard.getToday(this.today).subscribe({
      next: (data) => {
        this.sections = this.buildSections(data)
        this.loading = false
      },
      error: () => {
        this.failed = true
        this.loading = false
      },
    })
  }

  private buildSections(data: DashboardToday): TodaySection[] {
    const sections: TodaySection[] = [
      {
        title: 'Transactions', icon: 'tabler:arrows-exchange', link: '/transactions', total: data.transactions.total,
        rows: data.transactions.items.map(t => this.dated(t.description, `${t.type} ${this.amount(t.amount)}`, t.date)),
      },
      {
        title: 'Maintenance', icon: 'tabler:car', link: '/vehicles', total: data.maintenance.total,
        rows: data.maintenance.items.map(m => ({
          label: `${m.vehicleName}: ${m.type}`,
          detail: this.mileage(m.remainingMileage),
          date: m.nextDate,
          overdue: m.overdue,
        })),
      },
      {
        title: 'Goals', icon: 'tabler:target', link: '/goals', total: data.goals.total,
        rows: data.goals.items.map(g => this.dated(g.name, `${this.amount(g.currentAmount)} of ${this.amount(g.targetAmount)}`, g.deadline)),
      },
    ]
    return sections.filter(s => s.total > 0)
  }

  // Dates are yyyy-MM-dd strings, so they compare correctly as text.
  private dated(label: string, detail: string, date: string): TodayRow {
    return { label, detail, date, overdue: date < this.today }
  }

  private amount(value: number) {
    return this.decimal.transform(value, '1.2-2') ?? ''
  }

  private mileage(remaining: number | null) {
    if (remaining === null) {
      return ''
    }
    if (remaining < 0) {
      return `${-remaining} past due mileage`
    }
    return `${remaining} mileage left`
  }
}

function localDate(date: Date) {
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${date.getFullYear()}-${month}-${day}`
}
