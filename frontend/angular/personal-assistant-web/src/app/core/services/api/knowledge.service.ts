import { HttpClient } from '@angular/common/http'
import { Injectable } from '@angular/core'
import { API_BASE } from '../../../constants'

export type KnowledgeStatus = 'NotStarted' | 'InProgress' | 'Mastered'
export type KnowledgeLinkType = 'Prerequisite' | 'Related'
export type KnowledgeItemKind = 'Read' | 'Practice' | 'Question'

export interface KnowledgeNodeRequest {
  name: string
  description: string
  color: string
  icon: string
  notes: string
  parentId: number | null
}

export interface KnowledgeNode extends KnowledgeNodeRequest {
  id: number
  x: number | null
  y: number | null
  mastery: number
  status: KnowledgeStatus
  locked: boolean
  itemCount: number
  doneCount: number
}

export interface KnowledgeLink {
  id: number
  fromNodeId: number
  toNodeId: number
  type: KnowledgeLinkType
}

export interface KnowledgeGraph {
  nodes: KnowledgeNode[]
  links: KnowledgeLink[]
  next: { nodeId: number; unlocks: number }[]
}

export interface KnowledgeItemRequest {
  title: string
  kind: KnowledgeItemKind
  url: string | null
  points: number
  isDone: boolean
  notes: string
}

export interface KnowledgeItem extends KnowledgeItemRequest {
  id: number
  nodeId: number
  order: number
  completedAt: string | null
}

export interface KnowledgeImportResult {
  imported: number
  skipped: number
  errors: string[]
}

@Injectable({ providedIn: 'root' })
export class KnowledgeService {
  private url = `${API_BASE}/api/knowledge`
  constructor(private http: HttpClient) {}

  getGraph() { return this.http.get<KnowledgeGraph>(`${this.url}/graph`) }

  createNode(node: KnowledgeNodeRequest) { return this.http.post<{ id: number }>(`${this.url}/nodes`, node) }
  updateNode(id: number, node: KnowledgeNodeRequest) { return this.http.put<{ id: number }>(`${this.url}/nodes/${id}`, node) }
  savePosition(id: number, x: number, y: number) { return this.http.put<void>(`${this.url}/nodes/${id}/position`, { x, y }) }
  deleteNode(id: number) { return this.http.delete<void>(`${this.url}/nodes/${id}`) }

  createLink(fromNodeId: number, toNodeId: number, type: KnowledgeLinkType) {
    return this.http.post<KnowledgeLink>(`${this.url}/links`, { fromNodeId, toNodeId, type })
  }
  deleteLink(id: number) { return this.http.delete<void>(`${this.url}/links/${id}`) }

  getItems(nodeId: number) { return this.http.get<KnowledgeItem[]>(`${this.url}/nodes/${nodeId}/items`) }
  createItem(nodeId: number, item: KnowledgeItemRequest) { return this.http.post<KnowledgeItem>(`${this.url}/nodes/${nodeId}/items`, item) }
  updateItem(id: number, item: KnowledgeItemRequest) { return this.http.put<KnowledgeItem>(`${this.url}/items/${id}`, item) }
  deleteItem(id: number) { return this.http.delete<void>(`${this.url}/items/${id}`) }
  importCsv(nodeId: number, csv: string) { return this.http.post<KnowledgeImportResult>(`${this.url}/nodes/${nodeId}/import-csv`, { csv }) }
}
