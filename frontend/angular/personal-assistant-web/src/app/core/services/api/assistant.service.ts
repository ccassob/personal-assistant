import { HttpClient } from '@angular/common/http'
import { Injectable } from '@angular/core'
import { API_BASE } from '../../../constants'

export interface ChatTurn {
  role: 'user' | 'assistant'
  content: string
}

export interface AssistantChatResponse {
  reply: string
}

@Injectable({ providedIn: 'root' })
export class AssistantService {
  private url = `${API_BASE}/api/assistant`
  constructor(private http: HttpClient) {}

  chat(messages: ChatTurn[], today: string) {
    return this.http.post<AssistantChatResponse>(`${this.url}/chat`, { messages, today })
  }
}
