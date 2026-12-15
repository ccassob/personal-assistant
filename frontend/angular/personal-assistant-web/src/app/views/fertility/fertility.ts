import { Component, OnInit, CUSTOM_ELEMENTS_SCHEMA } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { CycleDay, CycleLog, CycleSummary, FertilityService } from '../../core/services/api/fertility.service'

const MONTHS = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre']

function iso(d: Date): string {
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${d.getFullYear()}-${m}-${day}`
}

interface DayForm {
  flow: string
  breastTenderness: number
  basalTemp: number | null
  cervicalMucus: string
  lhTest: string
  intercourse: string
  notes: string
}

@Component({
  selector: 'app-fertility',
  imports: [FormsModule],
  schemas: [CUSTOM_ELEMENTS_SCHEMA],
  styles: [`
    .cal-grid { display: grid; grid-template-columns: repeat(7, 1fr); gap: 4px; }
    .cal-head { text-align: center; font-weight: 600; font-size: .8rem; color: var(--bs-secondary-color); }
    .cal-cell { min-height: 78px; border-radius: 6px; padding: 4px 6px; cursor: pointer; border: 2px solid transparent; position: relative; }
    .cal-cell.empty { background: transparent; cursor: default; }
    .cal-cell.today { border-color: var(--bs-dark); }
    .cal-cell.predicted { opacity: .65; border-style: dashed; border-color: rgba(0,0,0,.25); }
    .cal-cell.today.predicted { border-color: var(--bs-dark); }
    .st-Period { background: #f8c9cf; }
    .st-Fertile { background: #ffd8a8; }
    .st-Caution { background: #fff3bf; }
    .st-Safe { background: #c3f0d0; }
    .st-Unknown { background: var(--bs-tertiary-bg); }
    .dot { display: inline-block; width: 10px; height: 10px; border-radius: 3px; margin-right: 4px; }
    .num { font-weight: 600; font-size: .9rem; }
    .marks { font-size: .7rem; line-height: 1.2; }
    .cal-cell { color: #212529; }
  `],
  template: `
    <div class="container-fluid">
      <div class="page-title-box d-flex align-items-center justify-content-between">
        <h4 class="page-title">Fertilidad</h4>
      </div>

      <div class="alert alert-warning py-2 small">
        <iconify-icon icon="tabler:alert-triangle" width="16"></iconify-icon>
        Estimación por calendario y síntomas: <strong>no es un anticonceptivo fiable</strong>. Con ciclos irregulares o pocos datos, usa protección adicional.
      </div>

      @if (summary) {
        <div class="row g-3 mb-3">
          <div class="col-md-3">
            <div class="card h-100"><div class="card-body">
              <small class="text-muted d-block">Hoy</small>
              <span class="badge fs-6 st-{{ summary.todayState }}" style="color:#212529">{{ stateLabel(summary.todayState) }}</span>
              @if (summary.cycleDay) { <small class="d-block mt-1">Día {{ summary.cycleDay }} del ciclo</small> }
              @if (summary.hint) { <small class="d-block text-muted mt-1">{{ summary.hint }}</small> }
            </div></div>
          </div>
          <div class="col-md-3">
            <div class="card h-100"><div class="card-body">
              <small class="text-muted d-block">Próxima regla</small>
              @if (summary.nextPeriodStart) {
                <strong>{{ summary.nextPeriodStart }}</strong>
                @if (summary.nextPeriodEarliest !== summary.nextPeriodLatest) {
                  <small class="d-block text-muted">Entre {{ summary.nextPeriodEarliest }} y {{ summary.nextPeriodLatest }}</small>
                }
              } @else { <span class="text-muted">Registra el primer día de regla</span> }
            </div></div>
          </div>
          <div class="col-md-3">
            <div class="card h-100"><div class="card-body">
              <small class="text-muted d-block">Próxima ovulación</small>
              @if (summary.nextOvulation) {
                <strong>{{ summary.nextOvulation }}</strong>
                @if (summary.nextOvulationConfirmed) { <small class="d-block text-success">Confirmada</small> } @else { <small class="d-block text-muted">Estimada</small> }
                <small class="d-block text-muted">Ventana fértil: {{ summary.fertileWindowStart }} → {{ summary.fertileWindowEnd }}</small>
              } @else { <span class="text-muted">—</span> }
            </div></div>
          </div>
          <div class="col-md-3">
            <div class="card h-100"><div class="card-body">
              <small class="text-muted d-block">Datos del ciclo</small>
              <strong>{{ summary.averageCycleLength }} días</strong> promedio
              <small class="d-block text-muted">±{{ summary.cycleLengthDeviation }} · {{ summary.cycleCount }} ciclos</small>
              <small class="d-block">Confianza: <span class="badge" [class.bg-success]="summary.confidence==='High'" [class.bg-warning]="summary.confidence==='Medium'" [class.bg-danger]="summary.confidence==='Low'">{{ confidenceLabel(summary.confidence) }}</span></small>
            </div></div>
          </div>
        </div>
      }

      <div class="card">
        <div class="card-body">
          <div class="d-flex align-items-center justify-content-between mb-3">
            <button class="btn btn-outline-secondary btn-sm" (click)="shift(-1)"><iconify-icon icon="tabler:chevron-left"></iconify-icon></button>
            <h5 class="mb-0">{{ monthName }} {{ year }}</h5>
            <div class="d-flex gap-2">
              <button class="btn btn-outline-secondary btn-sm" (click)="goToday()">Hoy</button>
              <button class="btn btn-outline-secondary btn-sm" (click)="shift(1)"><iconify-icon icon="tabler:chevron-right"></iconify-icon></button>
            </div>
          </div>

          <div class="d-flex flex-wrap gap-3 small mb-3">
            <span><span class="dot st-Period"></span>Regla</span>
            <span><span class="dot st-Fertile"></span>Fértil (riesgo alto)</span>
            <span><span class="dot st-Caution"></span>Precaución</span>
            <span><span class="dot st-Safe"></span>Seguro</span>
            <span>🥚 Ovulación</span>
            <span>⚠️ Relación sin protección en día de riesgo</span>
            <span class="text-muted">Borde punteado = predicción</span>
          </div>

          <div class="cal-grid mb-1">
            @for (w of weekdays; track w) { <div class="cal-head">{{ w }}</div> }
          </div>
          <div class="cal-grid">
            @for (b of blanks; track $index) { <div class="cal-cell empty"></div> }
            @for (d of days; track d.date) {
              <div class="cal-cell st-{{ d.state }}" [class.today]="d.date === todayIso" [class.predicted]="d.isPredicted" (click)="openDay(d)">
                <div class="d-flex justify-content-between">
                  <span class="num">{{ dayNumber(d.date) }}</span>
                  <span class="marks">
                    @if (d.isOvulation) { <span [title]="d.ovulationConfirmed ? 'Ovulación confirmada' : 'Ovulación estimada'">🥚{{ d.ovulationConfirmed ? '✓' : '' }}</span> }
                    @if (d.warning) { <span title="Relación sin protección en día de riesgo">⚠️</span> }
                  </span>
                </div>
                <div class="marks">
                  @if (d.isPeriodStart) { <div>Inicio regla</div> }
                  @if (d.log) {
                    @if (d.log.breastTenderness > 0) { <div title="Sensibilidad en senos">Senos {{ '●'.repeat(d.log.breastTenderness) }}</div> }
                    @if (d.log.basalTemp) { <div>{{ d.log.basalTemp }}°</div> }
                    @if (d.log.cervicalMucus !== 'None') { <div>Moco: {{ mucusLabel(d.log.cervicalMucus) }}</div> }
                    @if (d.log.lhTest === 'Positive') { <div>LH+</div> }
                    @if (d.log.intercourse !== 'None') { <div>{{ d.log.intercourse === 'Protected' ? 'Rel. prot.' : 'Rel. sin prot.' }}</div> }
                  }
                </div>
              </div>
            }
          </div>
        </div>
      </div>
    </div>

    @if (showModal) {
      <div class="modal show d-block" tabindex="-1" style="background:rgba(0,0,0,.5)">
        <div class="modal-dialog">
          <div class="modal-content">
            <div class="modal-header">
              <h5 class="modal-title">{{ selected?.date }}</h5>
              <button type="button" class="btn-close" (click)="closeForm()"></button>
            </div>
            <div class="modal-body">
              @if (selected) {
                <p class="small mb-3">
                  <span class="badge st-{{ selected.state }}" style="color:#212529">{{ stateLabel(selected.state) }}</span>
                  @if (selected.cycleDay) { <span class="ms-2 text-muted">Día {{ selected.cycleDay }} del ciclo</span> }
                  @if (selected.isPredicted) { <span class="ms-2 text-muted">(predicción)</span> }
                  @if (selected.hint) { <span class="d-block text-muted mt-1">{{ selected.hint }}</span> }
                </p>
              }
              <div class="row">
                <div class="col-6 mb-3">
                  <label class="form-label">Flujo menstrual</label>
                  <select class="form-select" [(ngModel)]="form.flow">
                    <option value="None">Ninguno</option>
                    <option value="Spotting">Manchado (spotting)</option>
                    <option value="Light">Ligero</option>
                    <option value="Medium">Medio</option>
                    <option value="Heavy">Abundante</option>
                  </select>
                </div>
                <div class="col-6 mb-3">
                  <label class="form-label">Sensibilidad en senos</label>
                  <select class="form-select" [(ngModel)]="form.breastTenderness">
                    <option [ngValue]="0">Ninguna</option>
                    <option [ngValue]="1">Leve</option>
                    <option [ngValue]="2">Moderada</option>
                    <option [ngValue]="3">Fuerte</option>
                  </select>
                </div>
                <div class="col-6 mb-3">
                  <label class="form-label">Temperatura basal (°C)</label>
                  <input type="number" class="form-control" [(ngModel)]="form.basalTemp" min="34" max="42" step="0.01" placeholder="36.45">
                </div>
                <div class="col-6 mb-3">
                  <label class="form-label">Moco cervical</label>
                  <select class="form-select" [(ngModel)]="form.cervicalMucus">
                    <option value="None">Sin registrar</option>
                    <option value="Dry">Seco</option>
                    <option value="Sticky">Pegajoso</option>
                    <option value="Creamy">Cremoso</option>
                    <option value="EggWhite">Clara de huevo</option>
                  </select>
                </div>
                <div class="col-6 mb-3">
                  <label class="form-label">Prueba de ovulación (LH)</label>
                  <select class="form-select" [(ngModel)]="form.lhTest">
                    <option value="None">No hecha</option>
                    <option value="Negative">Negativa</option>
                    <option value="Positive">Positiva</option>
                  </select>
                </div>
                <div class="col-6 mb-3">
                  <label class="form-label">Relación sexual</label>
                  <select class="form-select" [(ngModel)]="form.intercourse">
                    <option value="None">No</option>
                    <option value="Protected">Con protección</option>
                    <option value="Unprotected">Sin protección</option>
                  </select>
                </div>
              </div>
              <div class="mb-1">
                <label class="form-label">Notas</label>
                <textarea class="form-control" rows="2" maxlength="500" [(ngModel)]="form.notes"></textarea>
              </div>
              @if (error) { <div class="text-danger small mt-2">{{ error }}</div> }
            </div>
            <div class="modal-footer">
              @if (selected?.log) {
                <button class="btn btn-outline-danger me-auto" (click)="remove()">Borrar registro</button>
              }
              <button class="btn btn-secondary" (click)="closeForm()">Cancelar</button>
              <button class="btn btn-primary" (click)="save()">Guardar</button>
            </div>
          </div>
        </div>
      </div>
    }
  `,
})
export class Fertility implements OnInit {
  weekdays = ['Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb', 'Dom']
  todayIso = iso(new Date())
  month = new Date().getMonth() + 1
  year = new Date().getFullYear()
  days: CycleDay[] = []
  blanks: number[] = []
  summary: CycleSummary | null = null
  showModal = false
  selected: CycleDay | null = null
  form: DayForm = this.emptyForm()
  error = ''

  constructor(private svc: FertilityService) {}

  get monthName() { return MONTHS[this.month - 1] }

  ngOnInit() { this.load() }

  load() {
    this.svc.getCalendar(this.month, this.year, this.todayIso).subscribe(days => {
      this.days = days
      const first = new Date(this.year, this.month - 1, 1).getDay()
      this.blanks = Array.from({ length: (first + 6) % 7 })
    })
    this.svc.getSummary(this.todayIso).subscribe(s => this.summary = s)
  }

  shift(delta: number) {
    const d = new Date(this.year, this.month - 1 + delta, 1)
    this.month = d.getMonth() + 1
    this.year = d.getFullYear()
    this.load()
  }

  goToday() {
    const d = new Date()
    this.month = d.getMonth() + 1
    this.year = d.getFullYear()
    this.load()
  }

  dayNumber(date: string) { return Number(date.slice(8, 10)) }

  stateLabel(s: string) {
    const map: Record<string, string> = { Period: 'Regla', Fertile: 'Fértil', Caution: 'Precaución', Safe: 'Seguro', Unknown: 'Sin datos' }
    return map[s] ?? s
  }

  confidenceLabel(c: string) {
    const map: Record<string, string> = { High: 'Alta', Medium: 'Media', Low: 'Baja' }
    return map[c] ?? c
  }

  mucusLabel(m: string) {
    const map: Record<string, string> = { Dry: 'seco', Sticky: 'pegajoso', Creamy: 'cremoso', EggWhite: 'clara de huevo' }
    return map[m] ?? m
  }

  emptyForm(): DayForm {
    return { flow: 'None', breastTenderness: 0, basalTemp: null, cervicalMucus: 'None', lhTest: 'None', intercourse: 'None', notes: '' }
  }

  openDay(d: CycleDay) {
    this.selected = d
    this.error = ''
    this.form = d.log ? this.fromLog(d.log) : this.emptyForm()
    this.showModal = true
  }

  private fromLog(l: CycleLog): DayForm {
    return { flow: l.flow, breastTenderness: l.breastTenderness, basalTemp: l.basalTemp, cervicalMucus: l.cervicalMucus, lhTest: l.lhTest, intercourse: l.intercourse, notes: l.notes }
  }

  closeForm() { this.showModal = false }

  save() {
    if (!this.selected) return
    const body = { ...this.form, basalTemp: this.form.basalTemp === null || (this.form.basalTemp as unknown) === '' ? null : this.form.basalTemp }
    this.svc.saveLog(this.selected.date, body).subscribe({
      next: () => { this.load(); this.closeForm() },
      error: e => this.error = typeof e.error === 'string' ? e.error : 'No se pudo guardar',
    })
  }

  remove() {
    if (!this.selected) return
    if (confirm('¿Borrar el registro de este día?')) {
      this.svc.deleteLog(this.selected.date).subscribe(() => { this.load(); this.closeForm() })
    }
  }
}
