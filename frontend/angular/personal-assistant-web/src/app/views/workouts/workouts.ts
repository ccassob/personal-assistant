import { Component, CUSTOM_ELEMENTS_SCHEMA, OnInit } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { ApexAxisChartSeries, ApexChart, ApexDataLabels, ApexXAxis, NgApexchartsModule } from 'ng-apexcharts'
import {
  CheckInRequest, Readiness, READINESS_LEVELS, WorkoutExercise, WorkoutService, WorkoutSession, WorkoutSessionRequest, WorkoutSet,
} from '../../core/services/api/workout.service'

const TYPES: Record<string, string> = {
  Strength: 'Pesas', Running: 'Correr', Cycling: 'Bicicleta', Sport: 'Deporte', Mobility: 'Movilidad', Other: 'Otro',
}

function iso(d: Date): string {
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${d.getFullYear()}-${m}-${day}`
}

@Component({
  selector: 'app-workouts',
  imports: [FormsModule, NgApexchartsModule],
  schemas: [CUSTOM_ELEMENTS_SCHEMA],
  template: `
    <div class="container-fluid">
      <div class="page-title-box d-flex align-items-center justify-content-between">
        <h4 class="page-title">Entrenamientos</h4>
        <button class="btn btn-primary btn-sm" (click)="openForm()">
          <iconify-icon icon="tabler:plus"></iconify-icon> Nuevo entrenamiento
        </button>
      </div>

      @if (error) { <div class="alert alert-danger py-2">{{ error }}</div> }

      <div class="row g-3 mb-3">
        <div class="col-lg-5">
          <div class="card h-100">
            <div class="card-header"><h5 class="card-title mb-0">¿Entreno hoy?</h5></div>
            <div class="card-body">
              @if (readiness) {
                <div class="d-flex align-items-center gap-3 mb-3">
                  <div class="rounded-circle d-flex align-items-center justify-content-center text-white fw-bold fs-2 flex-shrink-0"
                       style="width:96px;height:96px" [style.background-color]="levels[readiness.level].color">
                    {{ readiness.score ?? '—' }}
                  </div>
                  <div>
                    <h5 class="mb-1">{{ levels[readiness.level].label }}</h5>
                    @if (readiness.hasCheckIn) {
                      <small class="text-muted">
                        Bienestar {{ readiness.wellnessScore }} · Descanso {{ readiness.restScore }} ·
                        Carga {{ readiness.loadScore ?? 'sin historial suficiente' }}
                      </small>
                    }
                  </div>
                </div>
                <ul class="mb-2">
                  @for (reason of readiness.reasons; track reason) { <li>{{ reason }}</li> }
                </ul>
              }
              <small class="text-muted">Es orientativo, no una medida médica. Con dolor agudo o enfermedad, descansa.</small>
            </div>
          </div>
        </div>

        <div class="col-lg-7">
          <div class="card h-100">
            <div class="card-header"><h5 class="card-title mb-0">Check-in de hoy</h5></div>
            <div class="card-body">
              <div class="row g-2">
                <div class="col-6 col-md-4">
                  <label class="form-label" for="sleepHours">Horas de sueño</label>
                  <input id="sleepHours" type="number" class="form-control" min="0" max="24" step="0.5" [(ngModel)]="checkIn.sleepHours">
                </div>
                <div class="col-6 col-md-4">
                  <label class="form-label" for="sleepQuality">Calidad del sueño</label>
                  <select id="sleepQuality" class="form-select" [(ngModel)]="checkIn.sleepQuality">
                    <option [ngValue]="1">1 · Muy mala</option>
                    <option [ngValue]="2">2 · Mala</option>
                    <option [ngValue]="3">3 · Regular</option>
                    <option [ngValue]="4">4 · Buena</option>
                    <option [ngValue]="5">5 · Muy buena</option>
                  </select>
                </div>
                @for (field of ratingFields; track field.key) {
                  <div class="col-6 col-md-4">
                    <label class="form-label" [for]="field.key">{{ field.label }}</label>
                    <select [id]="field.key" class="form-select" [(ngModel)]="checkIn[field.key]">
                      <option [ngValue]="1">1 · Nada</option>
                      <option [ngValue]="2">2 · Poco</option>
                      <option [ngValue]="3">3 · Normal</option>
                      <option [ngValue]="4">4 · Bastante</option>
                      <option [ngValue]="5">5 · Mucho</option>
                    </select>
                  </div>
                }
                <div class="col-6 col-md-4">
                  <label class="form-label" for="heartRate">Pulso en reposo (opcional)</label>
                  <input id="heartRate" type="number" class="form-control" min="30" max="220" [(ngModel)]="checkIn.restingHeartRate">
                </div>
              </div>
              <div class="form-check mt-3">
                <input id="sick" type="checkbox" class="form-check-input" [(ngModel)]="checkIn.sickOrInjured">
                <label class="form-check-label" for="sick">Estoy con enfermedad o dolor agudo</label>
              </div>
              <button class="btn btn-primary mt-3" [disabled]="checkIn.sleepHours === null" (click)="saveCheckIn()">Guardar check-in</button>
            </div>
          </div>
        </div>
      </div>

      <div class="card mb-3">
        <div class="card-header"><h5 class="card-title mb-0">Carga de las últimas 8 semanas (minutos × esfuerzo)</h5></div>
        <div class="card-body">
          <apx-chart [series]="series" [chart]="chart" [xaxis]="xaxis" [dataLabels]="dataLabels"></apx-chart>
        </div>
      </div>

      <div class="card">
        <div class="card-header"><h5 class="card-title mb-0">Entrenamientos recientes</h5></div>
        <div class="table-responsive">
          <table class="table table-hover mb-0 align-middle">
            <thead>
              <tr><th>Fecha</th><th>Tipo</th><th>Ejercicios</th><th>Músculos</th><th>Min</th><th>Esfuerzo</th><th>Carga</th><th></th></tr>
            </thead>
            <tbody>
              @for (s of sessions; track s.id) {
                <tr>
                  <td>{{ s.date }}</td>
                  <td>{{ types[s.type] }} @if (s.notes) { <small class="d-block text-muted">{{ s.notes }}</small> }</td>
                  <td>
                    @for (e of s.exercises; track $index) {
                      <div class="mb-1">
                        <strong>{{ e.name }}</strong>
                        <small class="d-block text-muted">{{ describe(e) }}</small>
                      </div>
                    }
                  </td>
                  <td>{{ s.muscleGroups.join(', ') }}</td>
                  <td>{{ s.durationMinutes }}</td>
                  <td>{{ s.effort }}</td>
                  <td>{{ s.load }}</td>
                  <td class="text-end text-nowrap">
                    <button class="btn btn-sm btn-outline-secondary me-1" aria-label="Editar" (click)="openForm(s)"><iconify-icon icon="tabler:edit"></iconify-icon></button>
                    <button class="btn btn-sm btn-outline-danger" aria-label="Borrar" (click)="remove(s)"><iconify-icon icon="tabler:trash"></iconify-icon></button>
                  </td>
                </tr>
              } @empty {
                <tr><td colspan="8" class="text-center text-muted">Todavía no hay entrenamientos.</td></tr>
              }
            </tbody>
          </table>
        </div>
      </div>
    </div>

    @if (showModal) {
      <div class="modal show d-block" tabindex="-1" style="background:rgba(0,0,0,.5)">
        <div class="modal-dialog modal-lg modal-dialog-scrollable">
          <div class="modal-content">
            <div class="modal-header">
              <h5 class="modal-title">{{ editingId ? 'Editar entrenamiento' : 'Nuevo entrenamiento' }}</h5>
              <button type="button" class="btn-close" aria-label="Cerrar" (click)="closeForm()"></button>
            </div>
            <div class="modal-body">
              <div class="row g-2">
                <div class="col-6">
                  <label class="form-label" for="date">Fecha</label>
                  <input id="date" type="date" class="form-control" [(ngModel)]="form.date">
                </div>
                <div class="col-6">
                  <label class="form-label" for="type">Tipo</label>
                  <select id="type" class="form-select" [(ngModel)]="form.type">
                    @for (t of typeKeys; track t) { <option [value]="t">{{ types[t] }}</option> }
                  </select>
                </div>
                <div class="col-6">
                  <label class="form-label" for="duration">Duración (min)</label>
                  <input id="duration" type="number" class="form-control" min="1" max="1440" [(ngModel)]="form.durationMinutes">
                </div>
                <div class="col-6">
                  <label class="form-label" for="effort">Esfuerzo (1–10): {{ form.effort }}</label>
                  <input id="effort" type="range" class="form-range" min="1" max="10" [(ngModel)]="form.effort">
                </div>
                <div class="col-12">
                  <span class="form-label d-block">Grupos musculares</span>
                  @for (m of muscles; track m) {
                    <button type="button" class="btn btn-sm me-1 mb-1" (click)="toggleMuscle(m)"
                            [class.btn-primary]="form.muscleGroups.includes(m)" [class.btn-outline-secondary]="!form.muscleGroups.includes(m)">{{ m }}</button>
                  }
                </div>
                <div class="col-12">
                  <span class="form-label d-block">Ejercicios</span>
                  @for (e of form.exercises; track e; let i = $index) {
                    <div class="border rounded p-2 mb-2">
                      <div class="d-flex gap-2 mb-2">
                        <input class="form-control" list="exerciseNames" maxlength="80" placeholder="Ejercicio" aria-label="Ejercicio" [(ngModel)]="e.name">
                        <select class="form-select w-auto" aria-label="Unidad" [(ngModel)]="e.unit">
                          <option value="lb">lb</option>
                          <option value="kg">kg</option>
                        </select>
                        <button type="button" class="btn btn-outline-danger" aria-label="Quitar ejercicio" (click)="form.exercises.splice(i, 1)"><iconify-icon icon="tabler:trash"></iconify-icon></button>
                      </div>
                      <div class="row g-1 small text-muted">
                        <div class="col-1">Serie</div><div class="col-3">Reps</div><div class="col-3">Tiempo (seg)</div><div class="col-4">Peso total</div>
                      </div>
                      @for (set of e.sets; track set; let j = $index) {
                        <div class="row g-1 mb-1 align-items-center">
                          <div class="col-1 text-center">{{ j + 1 }}</div>
                          <div class="col-3"><input type="number" class="form-control form-control-sm" min="1" aria-label="Repeticiones" [(ngModel)]="set.reps"></div>
                          <div class="col-3"><input type="number" class="form-control form-control-sm" min="1" aria-label="Segundos" [(ngModel)]="set.seconds"></div>
                          <div class="col-4"><input type="number" class="form-control form-control-sm" min="0" step="0.5" aria-label="Peso" [(ngModel)]="set.weight"></div>
                          <div class="col-1">
                            @if (e.sets.length > 1) { <button type="button" class="btn-close" aria-label="Quitar serie" (click)="e.sets.splice(j, 1)"></button> }
                          </div>
                        </div>
                      }
                      <div class="d-flex justify-content-between align-items-center">
                        <button type="button" class="btn btn-sm btn-link px-0" (click)="addSet(e)">+ Serie</button>
                        <small class="text-muted">{{ describeTotals(e) }}</small>
                      </div>
                    </div>
                  }
                  <datalist id="exerciseNames">
                    @for (name of exerciseNames; track name) { <option [value]="name"></option> }
                  </datalist>
                  <button type="button" class="btn btn-sm btn-outline-primary" (click)="addExercise()">+ Ejercicio</button>
                </div>
                <div class="col-12">
                  <label class="form-label" for="notes">Notas</label>
                  <textarea id="notes" class="form-control" rows="2" maxlength="500" [(ngModel)]="form.notes"></textarea>
                </div>
              </div>
              @if (formError) { <div class="text-danger small mt-2">{{ formError }}</div> }
            </div>
            <div class="modal-footer">
              <button class="btn btn-secondary" (click)="closeForm()">Cancelar</button>
              <button class="btn btn-primary" [disabled]="!form.date || !form.durationMinutes" (click)="save()">Guardar</button>
            </div>
          </div>
        </div>
      </div>
    }
  `,
})
export class Workouts implements OnInit {
  readonly today = iso(new Date())
  readonly levels = READINESS_LEVELS
  readonly types = TYPES
  readonly typeKeys = Object.keys(TYPES)
  readonly muscles = ['Pecho', 'Espalda', 'Piernas', 'Hombros', 'Brazos', 'Core']
  readonly ratingFields = [
    { key: 'soreness' as const, label: 'Dolor muscular' },
    { key: 'fatigue' as const, label: 'Cansancio' },
    { key: 'stress' as const, label: 'Estrés' },
  ]

  readiness: Readiness | null = null
  sessions: WorkoutSession[] = []
  checkIn: CheckInRequest = { sleepHours: null, sleepQuality: 3, soreness: 1, fatigue: 1, stress: 1, restingHeartRate: null, sickOrInjured: false }
  showModal = false
  editingId: number | null = null
  form: WorkoutSessionRequest = this.emptyForm()
  error = ''
  formError = ''

  series: ApexAxisChartSeries = []
  xaxis: ApexXAxis = { categories: [] }
  chart: ApexChart = { type: 'bar', height: 260, toolbar: { show: false } }
  dataLabels: ApexDataLabels = { enabled: false }

  constructor(private svc: WorkoutService) {}

  get exerciseNames() {
    const names = this.sessions.flatMap(s => s.exercises.map(e => e.name))
    return [...new Set(['Farmer walk', ...names])]
  }

  addExercise() {
    this.form.exercises.push({ name: '', unit: 'lb', sets: [{ reps: null, seconds: null, weight: null }] })
  }

  // A new set starts as a copy of the previous one, which is what usually repeats.
  addSet(exercise: WorkoutExercise) {
    exercise.sets.push({ ...exercise.sets[exercise.sets.length - 1] })
  }

  describe(exercise: WorkoutExercise) {
    const sets = exercise.sets.map(s => this.describeSet(s, exercise.unit)).join(' · ')
    return `${sets} — ${this.describeTotals(exercise)}`
  }

  describeTotals(exercise: WorkoutExercise) {
    const volume = exercise.sets.reduce((total, s) => total + (s.reps ?? 0) * (s.weight ?? 0), 0)
    const seconds = exercise.sets.reduce((total, s) => total + (s.seconds ?? 0), 0)
    const parts = [`${exercise.sets.length} series`]
    if (volume > 0) {
      parts.push(`volumen ${volume} ${exercise.unit}`)
    }
    if (seconds > 0) {
      parts.push(`${seconds} s en total`)
    }
    return parts.join(', ')
  }

  private describeSet(set: WorkoutSet, unit: string) {
    const parts: string[] = []
    if (set.reps) {
      parts.push(`${set.reps} reps`)
    }
    if (set.seconds) {
      parts.push(`${set.seconds} s`)
    }
    if (set.weight) {
      parts.push(`${set.weight} ${unit}`)
    }
    return parts.join(' × ')
  }

  ngOnInit() {
    this.svc.getCheckIn(this.today).subscribe(c => {
      if (c) {
        this.checkIn = c
      }
    })
    this.load()
  }

  load() {
    this.error = ''
    const from = new Date()
    from.setDate(from.getDate() - 55)
    const failed = () => { this.error = 'No se pudieron cargar los datos.' }
    this.svc.getReadiness(this.today).subscribe({ next: r => this.readiness = r, error: failed })
    this.svc.getSessions(iso(from)).subscribe({ next: s => this.sessions = s, error: failed })
    this.svc.getWeeklyLoad(this.today).subscribe({
      next: weeks => {
        this.series = [{ name: 'Carga', data: weeks.map(w => w.load) }]
        this.xaxis = { categories: weeks.map(w => w.from.slice(5)) }
      },
      error: failed,
    })
  }

  saveCheckIn() {
    const body = { ...this.checkIn, restingHeartRate: this.checkIn.restingHeartRate || null }
    this.svc.saveCheckIn(this.today, body).subscribe({
      next: () => this.load(),
      error: e => this.error = this.message(e),
    })
  }

  openForm(session?: WorkoutSession) {
    this.formError = ''
    if (session) {
      const { id, load, ...rest } = session
      this.editingId = id
      this.form = { ...rest, muscleGroups: [...rest.muscleGroups], exercises: structuredClone(rest.exercises) }
    } else {
      this.editingId = null
      this.form = this.emptyForm()
    }
    this.showModal = true
  }

  closeForm() { this.showModal = false }

  toggleMuscle(muscle: string) {
    if (this.form.muscleGroups.includes(muscle)) {
      this.form.muscleGroups = this.form.muscleGroups.filter(m => m !== muscle)
    } else {
      this.form.muscleGroups = [...this.form.muscleGroups, muscle]
    }
  }

  save() {
    const body = { ...this.form, effort: Number(this.form.effort) }
    let request = this.svc.createSession(body)
    if (this.editingId !== null) {
      request = this.svc.updateSession(this.editingId, body)
    }
    request.subscribe({
      next: () => { this.closeForm(); this.load() },
      error: e => this.formError = this.message(e),
    })
  }

  remove(session: WorkoutSession) {
    if (confirm(`¿Borrar el entrenamiento del ${session.date}?`)) {
      this.svc.deleteSession(session.id).subscribe({
        next: () => this.load(),
        error: e => this.error = this.message(e),
      })
    }
  }

  private message(e: { error?: unknown }) {
    if (typeof e.error === 'string') {
      return e.error
    }
    return 'No se pudo guardar.'
  }

  private emptyForm(): WorkoutSessionRequest {
    return { date: iso(new Date()), type: 'Strength', muscleGroups: [], durationMinutes: 60, effort: 5, notes: '', exercises: [] }
  }
}
