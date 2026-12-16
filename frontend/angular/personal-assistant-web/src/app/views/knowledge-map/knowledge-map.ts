import { Component, CUSTOM_ELEMENTS_SCHEMA, ElementRef, NgZone, OnDestroy, OnInit, ViewChild } from '@angular/core'
import { FormsModule } from '@angular/forms'
import cytoscape from 'cytoscape'
import {
  KnowledgeGraph, KnowledgeItem, KnowledgeItemRequest, KnowledgeLink, KnowledgeLinkType,
  KnowledgeNode, KnowledgeNodeRequest, KnowledgeService,
} from '../../core/services/api/knowledge.service'

const STATUS_COLORS: Record<string, string> = { NotStarted: '#adb5bd', InProgress: '#0d6efd', Mastered: '#198754' }

@Component({
  selector: 'app-knowledge-map',
  imports: [FormsModule],
  schemas: [CUSTOM_ELEMENTS_SCHEMA],
  styles: [`
    .graph { height: 65vh; min-height: 420px; }
    .swatch { display: inline-block; width: 10px; height: 10px; border-radius: 50%; margin-right: 4px; }
    .connecting .graph { cursor: crosshair; }
  `],
  template: `
    <div class="container-fluid">
      <div class="page-title-box d-flex align-items-center justify-content-between">
        <h4 class="page-title">Knowledge Map</h4>
        <button class="btn btn-primary" (click)="openNodeForm()">
          <iconify-icon icon="tabler:plus" width="16"></iconify-icon> Nuevo nodo
        </button>
      </div>

      <ul class="nav nav-tabs mb-3">
        <li class="nav-item"><button type="button" class="nav-link" [class.active]="tab === 'map'" (click)="setTab('map')">Mapa</button></li>
        <li class="nav-item"><button type="button" class="nav-link" [class.active]="tab === 'list'" (click)="setTab('list')">Lista</button></li>
      </ul>

      @if (error) {
        <div class="alert alert-danger alert-dismissible py-2">
          {{ error }}
          <button type="button" class="btn-close py-2" (click)="error = ''"></button>
        </div>
      }

      @if (graph.next.length) {
        <div class="card mb-3">
          <div class="card-body py-2 d-flex flex-wrap align-items-center gap-2">
            <strong>Siguiente recomendado:</strong>
            @for (n of graph.next; track n.nodeId) {
              <button class="btn btn-sm btn-outline-primary" (click)="select(n.nodeId)">
                {{ nodeName(n.nodeId) }}
                @if (n.unlocks) { <span class="badge bg-primary ms-1" title="Nodos que desbloquea">{{ n.unlocks }}</span> }
              </button>
            }
          </div>
        </div>
      }

      <div class="d-flex flex-wrap gap-2 mb-2">
        <select class="form-select form-select-sm w-auto" [(ngModel)]="statusFilter" (ngModelChange)="render()">
          <option value="">Todos los estados</option>
          <option value="NotStarted">No iniciado</option>
          <option value="InProgress">En progreso</option>
          <option value="Mastered">Dominado</option>
          <option value="Locked">Bloqueado</option>
        </select>
        <select class="form-select form-select-sm w-auto" [(ngModel)]="groupFilter" (ngModelChange)="render(true)">
          <option [ngValue]="null">Todos los grupos</option>
          @for (g of groups; track g.id) { <option [ngValue]="g.id">{{ g.name }}</option> }
        </select>
      </div>

      <div class="row g-3">
        <div [class]="selected ? 'col-xl-8' : 'col-12'">
          <div class="card" [class.d-none]="tab !== 'map'" [class.connecting]="connectType">
            <div class="card-header d-flex flex-wrap align-items-center gap-2">
              <button class="btn btn-sm" [class]="connectType === 'Prerequisite' ? 'btn-primary' : 'btn-outline-primary'" (click)="toggleConnect('Prerequisite')">
                <iconify-icon icon="tabler:arrow-right"></iconify-icon> Conectar prerrequisito
              </button>
              <button class="btn btn-sm" [class]="connectType === 'Related' ? 'btn-primary' : 'btn-outline-primary'" (click)="toggleConnect('Related')">
                <iconify-icon icon="tabler:line-dashed"></iconify-icon> Conectar relacionado
              </button>
              <button class="btn btn-sm btn-outline-secondary" (click)="autoLayout()">Auto-layout</button>
              <span class="ms-auto small text-muted">
                @if (connectType) { Arrastra de un nodo a otro } @else {
                  <span class="swatch" style="background:#adb5bd"></span>No iniciado
                  <span class="swatch ms-2" style="background:#0d6efd"></span>En progreso
                  <span class="swatch ms-2" style="background:#198754"></span>Dominado
                  <span class="ms-2">🔒 Bloqueado</span>
                }
              </span>
            </div>
            <div class="card-body p-0"><div #graphHost class="graph"></div></div>
          </div>

          @if (tab === 'list') {
            <div class="card">
              <div class="table-responsive">
                <table class="table table-hover align-middle mb-0">
                  <thead><tr><th>Nodo</th><th>Grupo</th><th>Estado</th><th style="width:30%">Dominio</th><th>Items</th></tr></thead>
                  <tbody>
                    @for (n of filtered; track n.id) {
                      <tr role="button" (click)="select(n.id)">
                        <td><span class="swatch" [style.background]="n.color"></span>{{ n.name }} @if (n.locked) { 🔒 }</td>
                        <td>{{ n.parentId ? nodeName(n.parentId) : '—' }}</td>
                        <td>{{ statusLabel(n.status) }}</td>
                        <td>
                          <div class="progress" style="height:14px"><div class="progress-bar" [style.width.%]="n.mastery">{{ n.mastery }}%</div></div>
                        </td>
                        <td>{{ n.doneCount }}/{{ n.itemCount }}</td>
                      </tr>
                    } @empty {
                      <tr><td colspan="5" class="text-center text-muted py-4">Sin nodos</td></tr>
                    }
                  </tbody>
                </table>
              </div>
            </div>
          }
        </div>

        @if (selected) {
          <div class="col-xl-4">
            <div class="card">
              <div class="card-header d-flex align-items-center gap-2">
                <span class="swatch" [style.background]="selected.color"></span>
                @if (selected.icon) { <iconify-icon [attr.icon]="'tabler:' + selected.icon" width="18"></iconify-icon> }
                <h5 class="mb-0 me-auto">{{ selected.name }}</h5>
                <button class="btn btn-sm btn-outline-secondary" title="Editar" (click)="openNodeForm(selected)"><iconify-icon icon="tabler:edit"></iconify-icon></button>
                <button class="btn btn-sm btn-outline-danger" title="Borrar" (click)="deleteNode(selected)"><iconify-icon icon="tabler:trash"></iconify-icon></button>
                <button type="button" class="btn-close" (click)="closePanel()"></button>
              </div>
              <div class="card-body">
                <p class="mb-2">
                  <span class="badge" [style.background]="statusColor(selected.status)">{{ statusLabel(selected.status) }} · {{ selected.mastery }}%</span>
                  @if (selected.locked) { <span class="badge bg-warning text-dark ms-1">🔒 Faltan prerrequisitos</span> }
                </p>
                @if (selected.description) { <p class="mb-2">{{ selected.description }}</p> }
                @if (selected.notes) { <p class="small text-muted mb-2" style="white-space:pre-wrap">{{ selected.notes }}</p> }

                <h6 class="mt-3">Relaciones</h6>
                @for (l of selectedLinks; track l.id) {
                  <div class="d-flex align-items-center small">
                    <span class="me-auto">{{ linkLabel(l) }}</span>
                    <button class="btn btn-sm btn-link text-danger p-0" title="Quitar" (click)="deleteLink(l)"><iconify-icon icon="tabler:x"></iconify-icon></button>
                  </div>
                } @empty { <small class="text-muted">Sin relaciones</small> }
                <div class="input-group input-group-sm mt-2">
                  <select class="form-select" [(ngModel)]="linkKind">
                    <option value="requires">Requiere</option>
                    <option value="unlocks">Es requisito de</option>
                    <option value="related">Relacionado con</option>
                  </select>
                  <select class="form-select" [(ngModel)]="linkTargetId">
                    <option [ngValue]="null">Nodo…</option>
                    @for (n of graph.nodes; track n.id) { @if (n.id !== selected.id) { <option [ngValue]="n.id">{{ n.name }}</option> } }
                  </select>
                  <button class="btn btn-outline-primary" [disabled]="linkTargetId === null" (click)="addLink()">Añadir</button>
                </div>

                <h6 class="mt-3">Items</h6>
                @for (i of items; track i.id) {
                  <div class="d-flex align-items-start gap-2 mb-1">
                    <input type="checkbox" class="form-check-input mt-1" [checked]="i.isDone" (change)="toggleItem(i)">
                    <div class="me-auto">
                      <div [class.text-decoration-line-through]="i.isDone">{{ i.title }}</div>
                      <small class="text-muted">
                        {{ kindLabel(i.kind) }} · {{ i.points }} pts
                        @if (i.completedAt) { · {{ i.completedAt }} }
                        @if (i.url) { · <a [href]="i.url" target="_blank" rel="noopener">enlace</a> }
                      </small>
                      @if (i.notes) { <small class="d-block text-muted">{{ i.notes }}</small> }
                    </div>
                    <button class="btn btn-sm btn-link p-0" title="Editar" (click)="editItem(i)"><iconify-icon icon="tabler:edit"></iconify-icon></button>
                    <button class="btn btn-sm btn-link text-danger p-0" title="Borrar" (click)="deleteItem(i)"><iconify-icon icon="tabler:trash"></iconify-icon></button>
                  </div>
                } @empty { <small class="text-muted d-block mb-2">Sin items</small> }

                <div class="border rounded p-2 mt-2">
                  <input class="form-control form-control-sm mb-1" placeholder="Título del item" maxlength="300" [(ngModel)]="itemForm.title" (keyup.enter)="saveItem()">
                  <div class="input-group input-group-sm mb-1">
                    <select class="form-select" [(ngModel)]="itemForm.kind">
                      <option value="Read">Leer</option>
                      <option value="Practice">Practicar</option>
                      <option value="Question">Pregunta</option>
                    </select>
                    <input type="number" class="form-control" min="1" max="1000" title="Puntos" [(ngModel)]="itemForm.points">
                    <span class="input-group-text">pts</span>
                  </div>
                  <input class="form-control form-control-sm mb-1" placeholder="URL (opcional)" [(ngModel)]="itemForm.url">
                  <input class="form-control form-control-sm mb-1" placeholder="Notas (opcional)" [(ngModel)]="itemForm.notes">
                  <button class="btn btn-sm btn-primary" [disabled]="!itemForm.title.trim()" (click)="saveItem()">{{ editingItemId ? 'Guardar item' : 'Añadir item' }}</button>
                  @if (editingItemId) { <button class="btn btn-sm btn-link" (click)="resetItemForm()">Cancelar</button> }
                  <button class="btn btn-sm btn-link" (click)="showImport = !showImport">Importar CSV</button>
                  @if (showImport) {
                    <textarea class="form-control form-control-sm my-1" rows="4" placeholder="Title,Kind,Points,Url" [(ngModel)]="csv"></textarea>
                    <button class="btn btn-sm btn-outline-primary" [disabled]="!csv.trim()" (click)="importCsv()">Importar</button>
                    @if (importMessage) { <small class="d-block mt-1" style="white-space:pre-wrap">{{ importMessage }}</small> }
                  }
                </div>
              </div>
            </div>
          </div>
        }
      </div>
    </div>

    @if (showModal) {
      <div class="modal show d-block" tabindex="-1" style="background:rgba(0,0,0,.5)">
        <div class="modal-dialog">
          <div class="modal-content">
            <div class="modal-header">
              <h5 class="modal-title">{{ editingId ? 'Editar nodo' : 'Nuevo nodo' }}</h5>
              <button type="button" class="btn-close" (click)="closeForm()"></button>
            </div>
            <div class="modal-body">
              <label class="form-label">Nombre</label>
              <input class="form-control mb-2" maxlength="150" [(ngModel)]="form.name">
              <label class="form-label">Descripción</label>
              <textarea class="form-control mb-2" rows="2" [(ngModel)]="form.description"></textarea>
              <label class="form-label">Parte de (grupo)</label>
              <select class="form-select mb-2" [(ngModel)]="form.parentId">
                <option [ngValue]="null">Ninguno</option>
                @for (n of graph.nodes; track n.id) { @if (n.id !== editingId) { <option [ngValue]="n.id">{{ n.name }}</option> } }
              </select>
              <div class="row">
                <div class="col-4 mb-2">
                  <label class="form-label">Color</label>
                  <input type="color" class="form-control form-control-color w-100" [(ngModel)]="form.color">
                </div>
                <div class="col-8 mb-2">
                  <label class="form-label">Icono (Tabler)</label>
                  <input class="form-control" maxlength="60" placeholder="brain" [(ngModel)]="form.icon">
                </div>
              </div>
              <label class="form-label">Notas</label>
              <textarea class="form-control" rows="3" [(ngModel)]="form.notes"></textarea>
              @if (formError) { <div class="text-danger small mt-2">{{ formError }}</div> }
            </div>
            <div class="modal-footer">
              <button class="btn btn-secondary" (click)="closeForm()">Cancelar</button>
              <button class="btn btn-primary" [disabled]="!form.name.trim()" (click)="saveNode()">Guardar</button>
            </div>
          </div>
        </div>
      </div>
    }
  `,
})
export class KnowledgeMap implements OnInit, OnDestroy {
  graph: KnowledgeGraph = { nodes: [], links: [], next: [] }
  tab: 'map' | 'list' = 'map'
  statusFilter = ''
  groupFilter: number | null = null
  selectedId: number | null = null
  items: KnowledgeItem[] = []
  connectType: KnowledgeLinkType | null = null
  linkKind: 'requires' | 'unlocks' | 'related' = 'requires'
  linkTargetId: number | null = null
  itemForm = this.emptyItem()
  editingItemId: number | null = null
  showImport = false
  csv = ''
  importMessage = ''
  showModal = false
  editingId: number | null = null
  form = this.emptyNode()
  formError = ''
  error = ''

  private cy: cytoscape.Core | null = null
  private host: HTMLElement | null = null

  @ViewChild('graphHost', { static: true }) set graphHost(ref: ElementRef<HTMLElement>) {
    this.host = ref.nativeElement
  }

  constructor(
    private svc: KnowledgeService,
    private zone: NgZone,
  ) {}

  ngOnInit() {
    this.load()
  }

  ngOnDestroy() { this.cy?.destroy() }

  get selected() { return this.graph.nodes.find(n => n.id === this.selectedId) ?? null }

  get selectedLinks() {
    return this.graph.links.filter(l => l.fromNodeId === this.selectedId || l.toNodeId === this.selectedId)
  }

  get groups() {
    return this.graph.nodes.filter(n => this.graph.nodes.some(c => c.parentId === n.id))
  }

  /** Nodes matching the filters. */
  get filtered() {
    return this.graph.nodes.filter(n => {
      if (this.groupFilter !== null && n.id !== this.groupFilter && !this.isInside(n, this.groupFilter)) return false
      if (this.statusFilter === 'Locked') return n.locked
      return !this.statusFilter || n.status === this.statusFilter
    })
  }

  load() {
    this.svc.getGraph().subscribe({
      next: graph => {
        this.graph = graph
        if (this.groupFilter !== null && !this.groups.some(g => g.id === this.groupFilter)) this.groupFilter = null
        this.render()
      },
      error: e => this.fail(e),
    })
  }

  // ── Graph ──────────────────────────────────────────────────────────────

  /** Rebuilds the canvas; `fit` recentres it, otherwise the current zoom and pan are kept. */
  render(fit = false) {
    if (!this.host) return
    // Wait for the panel and tab classes to settle so cytoscape measures the right size.
    setTimeout(() => this.zone.runOutsideAngular(() => this.draw(fit)))
  }

  private draw(fit: boolean) {
    // A late response can arrive after the view was torn down; a detached host has no size or styles.
    if (!this.host?.isConnected || this.tab !== 'map') return
    const previous = this.cy && !fit ? { zoom: this.cy.zoom(), pan: this.cy.pan() } : null
    this.cy?.destroy()

    const nodes = this.visibleOnMap()
    const visible = new Set(nodes.map(n => n.id))
    const collapsed = new Set(nodes.filter(n => this.hasChildren(n.id) && !nodes.some(c => c.parentId === n.id)).map(n => n.id))
    const positions = new Map(nodes.map(n => [n.id, collapsed.has(n.id) ? this.centerOf(n) : { x: n.x, y: n.y }]))
    // Open groups take their position from their children, so only the drawn leaves need one.
    const leaves = nodes.filter(n => !nodes.some(c => c.parentId === n.id))
    const unplaced = leaves.filter(n => positions.get(n.id)!.x === null)
    const placed = leaves.filter(n => positions.get(n.id)!.x !== null).map(n => ({ ...n, ...positions.get(n.id)! }))
    const textColor = getComputedStyle(this.host).color

    const cy = cytoscape({
      container: this.host,
      elements: [
        ...nodes.map(n => ({
          data: {
            id: `n${n.id}`,
            nodeId: n.id,
            parent: n.parentId !== null && visible.has(n.parentId) ? `n${n.parentId}` : undefined,
            label: `${n.locked ? '🔒 ' : ''}${collapsed.has(n.id) ? '▸ ' : ''}${n.name}\n${n.mastery}%`,
            color: n.color,
            border: STATUS_COLORS[n.status],
          },
          position: { x: positions.get(n.id)!.x ?? 0, y: positions.get(n.id)!.y ?? 0 },
          classes: [n.locked ? 'locked' : '', collapsed.has(n.id) ? 'collapsed' : ''].join(' '),
        })),
        ...this.graph.links
          .filter(l => visible.has(l.fromNodeId) && visible.has(l.toNodeId))
          .map(l => ({ data: { id: `l${l.id}`, source: `n${l.fromNodeId}`, target: `n${l.toNodeId}` }, classes: l.type })),
      ],
      style: [
        {
          selector: 'node',
          style: {
            label: 'data(label)', 'text-wrap': 'wrap', 'text-valign': 'bottom', 'text-margin-y': 4, 'font-size': 12,
            color: textColor, 'background-color': 'data(color)', 'border-width': 5, 'border-color': 'data(border)', width: 40, height: 40,
          },
        },
        { selector: ':parent', style: { 'background-opacity': 0.12, shape: 'round-rectangle', 'text-valign': 'top', 'text-margin-y': -4, padding: '20px' } },
        { selector: 'node.collapsed', style: { shape: 'round-rectangle', width: 56, height: 44 } },
        { selector: 'node.locked', style: { opacity: 0.45 } },
        { selector: 'edge', style: { width: 2, 'line-color': '#8a939b', 'curve-style': 'bezier' } },
        { selector: 'edge.Prerequisite', style: { 'target-arrow-shape': 'triangle', 'target-arrow-color': '#8a939b' } },
        { selector: 'edge.Related', style: { 'line-style': 'dashed' } },
      ],
      layout: { name: 'preset' },
    })
    this.cy = cy
    cy.nodes('.collapsed').forEach(n => { n.scratch('origin', { ...n.position() }) })

    if (unplaced.length) this.placeNew(cy, unplaced, placed)
    if (previous) {
      cy.viewport(previous)
    } else {
      cy.fit(undefined, 40)
      if (cy.zoom() > 1.2) { cy.zoom(1.2); cy.center() }
    }

    cy.on('tap', 'node', e => {
      if (!this.connectType) this.zone.run(() => this.select(e.target.data('nodeId')))
    })
    cy.on('tap', e => {
      if (e.target === cy && !this.connectType && this.selectedId !== null) this.zone.run(() => this.goUp())
    })
    cy.on('dragfree', 'node', e => this.zone.run(() => this.persist(e.target)))
    this.bindConnect(cy)
  }

  /** In connect mode, dragging from one node and releasing over another creates the link. */
  private bindConnect(cy: cytoscape.Core) {
    cy.autoungrabify(this.connectType !== null)
    cy.userPanningEnabled(this.connectType === null)
    let source: number | null = null
    cy.on('tapstart', 'node', e => {
      if (this.connectType) source = e.target.data('nodeId')
    })
    cy.on('tapend', e => {
      const type = this.connectType
      const from = source
      source = null
      if (!type || from === null) return
      const to = this.nodeAt(cy, e.position)
      if (to !== null && to !== from) this.zone.run(() => this.createLink(from, to, type))
    })
  }

  /** Smallest node under a model position, so a child wins over the group around it. */
  private nodeAt(cy: cytoscape.Core, p: cytoscape.Position): number | null {
    let found: number | null = null
    let area = Infinity
    cy.nodes().forEach(node => {
      const box = node.boundingBox({ includeLabels: false, includeOverlays: false })
      if (p.x >= box.x1 && p.x <= box.x2 && p.y >= box.y1 && p.y <= box.y2 && box.w * box.h < area) {
        area = box.w * box.h
        found = node.data('nodeId')
      }
    })
    return found
  }

  /** A fresh map gets a full layout; later nodes are lined up to the right so nothing else moves. */
  private placeNew(cy: cytoscape.Core, unplaced: KnowledgeNode[], placed: KnowledgeNode[]) {
    if (!placed.length) {
      this.runLayout()
    } else {
      const x = Math.max(...placed.map(n => n.x!)) + 140
      const y = Math.min(...placed.map(n => n.y!))
      unplaced.forEach((n, i) => cy.$id(`n${n.id}`).position({ x, y: y + i * 90 }))
    }
    unplaced.forEach(n => this.savePosition(cy.$id(`n${n.id}`)))
  }

  private runLayout() {
    this.cy?.layout({ name: 'cose', animate: false, randomize: true, fit: true, padding: 40, boundingBox: { x1: 0, y1: 0, w: 800, h: 600 }, nodeDimensionsIncludeLabels: true }).run()
  }

  /** Groups take their position from their children, so only leaves are stored. */
  private persist(dragged: cytoscape.NodeSingular) {
    if (dragged.hasClass('collapsed')) {
      this.moveHidden(dragged)
      return
    }
    const leaves = dragged.isParent() ? dragged.descendants().filter(n => !n.isParent()) : dragged
    leaves.forEach(node => {
      const leaf = node as cytoscape.NodeSingular
      if (leaf.hasClass('collapsed')) this.moveHidden(leaf)
      else this.savePosition(leaf)
    })
  }

  /** Dragging a closed group moves everything inside it by the same distance. */
  private moveHidden(group: cytoscape.NodeSingular) {
    const origin = group.scratch('origin') as cytoscape.Position
    const { x, y } = group.position()
    const [dx, dy] = [x - origin.x, y - origin.y]
    group.scratch('origin', { x, y })
    const id = group.data('nodeId')
    const inside = this.graph.nodes.filter(n => n.x !== null && n.y !== null && this.isInside(n, id) && !this.hasChildren(n.id))
    if (!inside.length) {
      this.savePosition(group)
      return
    }
    inside.forEach(n => {
      n.x = n.x! + dx
      n.y = n.y! + dy
      this.svc.savePosition(n.id, n.x, n.y).subscribe({ error: e => this.fail(e) })
    })
  }

  /** Where a closed group is drawn: the middle of its content, or its own saved spot. */
  private centerOf(group: KnowledgeNode): { x: number | null; y: number | null } {
    const inside = this.graph.nodes.filter(n => n.x !== null && n.y !== null && this.isInside(n, group.id) && !this.hasChildren(n.id))
    if (!inside.length) return { x: group.x, y: group.y }
    const xs = inside.map(n => n.x!)
    const ys = inside.map(n => n.y!)
    return { x: (Math.min(...xs) + Math.max(...xs)) / 2, y: (Math.min(...ys) + Math.max(...ys)) / 2 }
  }

  private hasChildren(id: number) {
    return this.graph.nodes.some(n => n.parentId === id)
  }

  private ancestorIds(node: KnowledgeNode) {
    const ids: number[] = []
    let parent = node.parentId
    while (parent !== null && !ids.includes(parent)) {
      ids.push(parent)
      parent = this.graph.nodes.find(n => n.id === parent)?.parentId ?? null
    }
    return ids
  }

  /**
   * A selected node is shown alone, with its direct children. Otherwise only top nodes show (plus the
   * content of the filtered group); a status filter searches inside groups too.
   */
  private visibleOnMap() {
    const selected = this.selectedId
    if (selected !== null) return this.graph.nodes.filter(n => n.id === selected || n.parentId === selected)

    const open = new Set<number>()
    const group = this.graph.nodes.find(n => n.id === this.groupFilter)
    if (group) [group.id, ...this.ancestorIds(group)].forEach(id => open.add(id))
    return this.filtered.filter(n => this.statusFilter !== '' || this.ancestorIds(n).every(id => open.has(id)))
  }

  private goUp() {
    const parent = this.selected?.parentId ?? null
    if (parent === null) this.closePanel()
    else this.select(parent)
  }

  closePanel() {
    this.selectedId = null
    this.render(true)
  }

  private savePosition(node: cytoscape.NodeSingular) {
    const { x, y } = node.position()
    const model = this.graph.nodes.find(n => n.id === node.data('nodeId'))
    if (!model) return
    model.x = x
    model.y = y
    this.svc.savePosition(model.id, x, y).subscribe({ error: e => this.fail(e) })
  }

  autoLayout() {
    this.runLayout()
    this.cy?.nodes().filter(n => !n.isParent()).forEach(n => this.savePosition(n))
  }

  toggleConnect(type: KnowledgeLinkType) {
    this.connectType = this.connectType === type ? null : type
    this.render()
  }

  setTab(tab: 'map' | 'list') {
    this.tab = tab
    this.render(true)
  }

  // ── Nodes and links ────────────────────────────────────────────────────

  select(id: number) {
    const changed = this.selectedId !== id
    this.selectedId = id
    this.items = []
    this.linkTargetId = null
    this.showImport = false
    this.csv = ''
    this.importMessage = ''
    this.resetItemForm()
    this.loadItems()
    if (changed) this.render(true)
  }

  openNodeForm(node?: KnowledgeNode) {
    this.editingId = node?.id ?? null
    this.formError = ''
    this.form = node
      ? {
          name: node.name, description: node.description, color: node.color, icon: node.icon, notes: node.notes,
          parentId: node.parentId,
        }
      : this.emptyNode()
    this.showModal = true
  }

  closeForm() { this.showModal = false }

  saveNode() {
    const request = this.editingId ? this.svc.updateNode(this.editingId, this.form) : this.svc.createNode(this.form)
    request.subscribe({
      next: () => { this.closeForm(); this.load() },
      error: e => this.formError = this.message(e),
    })
  }

  deleteNode(node: KnowledgeNode) {
    if (!confirm(`¿Borrar "${node.name}" con sus items y relaciones?`)) return
    this.svc.deleteNode(node.id).subscribe({
      next: () => { this.selectedId = null; this.load() },
      error: e => this.fail(e),
    })
  }

  addLink() {
    if (this.selectedId === null || this.linkTargetId === null) return
    const [me, other] = [this.selectedId, this.linkTargetId]
    if (this.linkKind === 'requires') this.createLink(other, me, 'Prerequisite')
    else if (this.linkKind === 'unlocks') this.createLink(me, other, 'Prerequisite')
    else this.createLink(me, other, 'Related')
    this.linkTargetId = null
  }

  private createLink(from: number, to: number, type: KnowledgeLinkType) {
    this.error = ''
    this.svc.createLink(from, to, type).subscribe({ next: () => this.load(), error: e => this.fail(e) })
  }

  deleteLink(link: KnowledgeLink) {
    this.svc.deleteLink(link.id).subscribe({ next: () => this.load(), error: e => this.fail(e) })
  }

  // ── Items ──────────────────────────────────────────────────────────────

  private loadItems() {
    const id = this.selectedId
    if (id === null) return
    this.svc.getItems(id).subscribe(items => {
      if (id === this.selectedId) this.items = items
    })
  }

  private afterItemChange() {
    this.loadItems()
    this.load()
  }

  saveItem() {
    if (this.selectedId === null || !this.itemForm.title.trim()) return
    const request = this.editingItemId
      ? this.svc.updateItem(this.editingItemId, this.itemForm)
      : this.svc.createItem(this.selectedId, this.itemForm)
    request.subscribe({
      next: () => { this.resetItemForm(); this.afterItemChange() },
      error: e => this.fail(e),
    })
  }

  editItem(i: KnowledgeItem) {
    this.editingItemId = i.id
    this.itemForm = { title: i.title, kind: i.kind, url: i.url, points: i.points, isDone: i.isDone, notes: i.notes }
  }

  resetItemForm() {
    this.editingItemId = null
    this.itemForm = this.emptyItem()
  }

  toggleItem(i: KnowledgeItem) {
    const body: KnowledgeItemRequest = { title: i.title, kind: i.kind, url: i.url, points: i.points, isDone: !i.isDone, notes: i.notes }
    this.svc.updateItem(i.id, body).subscribe({ next: () => this.afterItemChange(), error: e => this.fail(e) })
  }

  deleteItem(i: KnowledgeItem) {
    if (!confirm(`¿Borrar "${i.title}"?`)) return
    this.svc.deleteItem(i.id).subscribe({ next: () => this.afterItemChange(), error: e => this.fail(e) })
  }

  importCsv() {
    if (this.selectedId === null) return
    this.svc.importCsv(this.selectedId, this.csv).subscribe({
      next: r => {
        this.importMessage = [`${r.imported} importados, ${r.skipped} duplicados omitidos`, ...r.errors].join('\n')
        if (!r.errors.length) this.csv = ''
        this.afterItemChange()
      },
      error: e => this.fail(e),
    })
  }

  // ── Labels ─────────────────────────────────────────────────────────────

  nodeName(id: number) { return this.graph.nodes.find(n => n.id === id)?.name ?? '' }
  statusColor(status: string) { return STATUS_COLORS[status] }

  statusLabel(status: string) {
    const map: Record<string, string> = { NotStarted: 'No iniciado', InProgress: 'En progreso', Mastered: 'Dominado' }
    return map[status] ?? status
  }

  kindLabel(kind: string) {
    const map: Record<string, string> = { Read: 'Leer', Practice: 'Practicar', Question: 'Pregunta' }
    return map[kind] ?? kind
  }

  linkLabel(l: KnowledgeLink) {
    if (l.type === 'Related') return `Relacionado con ${this.nodeName(l.fromNodeId === this.selectedId ? l.toNodeId : l.fromNodeId)}`
    if (l.toNodeId === this.selectedId) return `Requiere ${this.nodeName(l.fromNodeId)}`
    return `Es requisito de ${this.nodeName(l.toNodeId)}`
  }

  private isInside(node: KnowledgeNode, groupId: number) {
    let parent = node.parentId
    while (parent !== null) {
      if (parent === groupId) return true
      parent = this.graph.nodes.find(n => n.id === parent)?.parentId ?? null
    }
    return false
  }

  private emptyNode(): KnowledgeNodeRequest {
    return { name: '', description: '', color: '#6f42c1', icon: '', notes: '', parentId: null }
  }

  private emptyItem(): KnowledgeItemRequest {
    return { title: '', kind: 'Read', url: null, points: 1, isDone: false, notes: '' }
  }

  private message(e: { error?: unknown }) {
    return typeof e.error === 'string' ? e.error : 'No se pudo completar la operación'
  }

  private fail(e: { error?: unknown }) { this.error = this.message(e) }
}
