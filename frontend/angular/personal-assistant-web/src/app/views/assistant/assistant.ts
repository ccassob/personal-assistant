import { Component, CUSTOM_ELEMENTS_SCHEMA, ElementRef, ViewChild, signal } from '@angular/core'
import { HttpErrorResponse } from '@angular/common/http'
import { FormsModule } from '@angular/forms'
import { AssistantService, ChatTurn } from '../../core/services/api/assistant.service'

const STORAGE_KEY = 'assistant_chat'
const MAX_CHARS = 2000

function localDate(): string {
  const d = new Date()
  const month = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')

  return `${d.getFullYear()}-${month}-${day}`
}

@Component({
  selector: 'app-assistant',
  imports: [FormsModule],
  schemas: [CUSTOM_ELEMENTS_SCHEMA],
  template: `
    <div class="container-fluid">
      <div class="row">
        <div class="col-12">
          <div class="page-title-box d-flex align-items-center justify-content-between">
            <h4 class="page-title">Asistente</h4>
            <button class="btn btn-outline-secondary" (click)="reset()" [disabled]="messages().length === 0 || loading()">
              <iconify-icon icon="tabler:refresh" width="16"></iconify-icon> Nueva conversación
            </button>
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-body d-flex flex-column" style="height:calc(100vh - 280px);min-height:360px">
          <div #scroller class="flex-grow-1 overflow-auto mb-3">
            @if (messages().length === 0) {
              <div class="text-muted text-center mt-5">
                <iconify-icon icon="tabler:message-chatbot" width="48"></iconify-icon>
                <p class="mt-2 mb-1">Pregúntame sobre tus finanzas del periodo actual.</p>
                <small>Ej: ¿En qué gasté más este mes? ¿Cuánto me falta para mi límite de comida?</small>
              </div>
            }
            @for (m of messages(); track $index) {
              <div class="d-flex mb-2" [class.justify-content-end]="m.role === 'user'">
                <div class="px-3 py-2 rounded" style="max-width:80%;white-space:pre-wrap"
                  [class.bg-primary]="m.role === 'user'" [class.text-white]="m.role === 'user'"
                  [style.background]="m.role === 'assistant' ? 'var(--bs-tertiary-bg)' : null">{{ m.content }}</div>
              </div>
            }
            @if (loading()) {
              <div class="d-flex mb-2">
                <div class="px-3 py-2 rounded text-muted" style="background:var(--bs-tertiary-bg)">Pensando…</div>
              </div>
            }
          </div>

          @if (error()) {
            <div class="alert alert-danger py-2 mb-2">{{ error() }}</div>
          }

          <form class="d-flex gap-2" (ngSubmit)="send()">
            <input class="form-control" name="draft" [(ngModel)]="draft" [maxLength]="maxChars"
              placeholder="Escribe tu pregunta…" autocomplete="off" [disabled]="loading()" />
            <button class="btn btn-primary" type="submit" [disabled]="loading() || !draft.trim()">
              <iconify-icon icon="tabler:send" width="16"></iconify-icon>
            </button>
          </form>
        </div>
      </div>
    </div>
  `
})
export class Assistant {
  @ViewChild('scroller') scroller?: ElementRef<HTMLElement>

  messages = signal<ChatTurn[]>(this.load())
  loading = signal(false)
  error = signal('')
  draft = ''
  maxChars = MAX_CHARS

  constructor(private assistantService: AssistantService) {}

  send() {
    const text = this.draft.trim()
    if (!text || this.loading()) { return }

    this.draft = ''
    this.error.set('')
    this.messages.update(list => [...list, { role: 'user', content: text }])
    this.persist()
    this.scrollDown()
    this.loading.set(true)

    this.assistantService.chat(this.messages(), localDate()).subscribe({
      next: res => {
        this.messages.update(list => [...list, { role: 'assistant', content: res.reply }])
        this.persist()
        this.loading.set(false)
        this.scrollDown()
      },
      error: (err: HttpErrorResponse) => {
        this.error.set(this.messageFor(err))
        this.loading.set(false)
      }
    })
  }

  reset() {
    this.messages.set([])
    this.error.set('')
    sessionStorage.removeItem(STORAGE_KEY)
  }

  private messageFor(err: HttpErrorResponse): string {
    if (err.status === 429) { return 'Demasiadas preguntas seguidas. Espera un minuto e intenta de nuevo.' }
    if (err.error?.message) { return err.error.message }

    return 'No se pudo contactar al asistente. Intenta de nuevo.'
  }

  private load(): ChatTurn[] {
    try {
      const raw = sessionStorage.getItem(STORAGE_KEY)
      if (raw) { return JSON.parse(raw) as ChatTurn[] }
    } catch {
      sessionStorage.removeItem(STORAGE_KEY)
    }

    return []
  }

  private persist() {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(this.messages()))
  }

  private scrollDown() {
    setTimeout(() => {
      const el = this.scroller?.nativeElement
      if (el) { el.scrollTop = el.scrollHeight }
    })
  }
}
