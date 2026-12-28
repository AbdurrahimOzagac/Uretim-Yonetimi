export type MachineStatus = 'Active' | 'Passive' | 'Maintenance'
export type ProductUnit = 'Piece' | 'Set' | 'Package' | 'Box'
export type WorkOrderStatus = 'Pending' | 'InProgress' | 'Completed' | 'Cancelled'
export type WorkOrderPriority = 'Low' | 'Normal' | 'High' | 'Urgent'
export type ScrapReason = 'Material' | 'MachineFault' | 'Setup' | 'OperatorError' | 'OutOfTolerance' | 'Other'

export type StopCategory = 'Breakdown' | 'PlannedMaintenance' | 'Setup' | 'Material' | 'NoStaff' | 'OutOfUse' | 'Other'
export type Role = 'Operator' | 'ShiftLead' | 'Planner' | 'Maintenance' | 'Management' | 'Admin'

export type Permission =
  | 'View' | 'Produce' | 'VoidAny' | 'ShortClose' | 'AssignOperators' | 'Plan' | 'StopMachines' | 'ManageMachines'
  | 'ViewReports' | 'CompareOperators' | 'ViewAudit' | 'ManageUsers' | 'Monitor'

export type Me = {
  id: number
  userName: string
  fullName: string
  mustChangePassword: boolean
  roles: Role[]
  permissions: Permission[]
}

/** openOrders: üzerindeki bekleyen ve devam eden iş sayısı. */
export type OperatorOption = { id: number; fullName: string; openOrders: number }

export type User = {
  id: number
  userName: string
  fullName: string
  isActive: boolean
  mustChangePassword: boolean
  roles: Role[]
  createdAt: string
}

export type AuditSubject = 'WorkOrder' | 'Machine' | 'Product' | 'User' | 'MachineType' | 'ProductCategory'
export type AuditAction =
  | 'Created' | 'Updated' | 'Started' | 'Paused' | 'FaultReported' | 'ShortClosed' | 'Cancelled' | 'Assigned'
  | 'ProductionVoided' | 'StatusChanged' | 'PasswordReset' | 'PasswordChanged' | 'Deleted'

export type AuditEntry = {
  id: number
  at: string
  userId: number
  userName: string
  action: AuditAction
  subject: AuditSubject
  subjectId: number
  subjectLabel: string
  changes: Record<string, { old: unknown; new: unknown }> | null
}

export type WorkOrderRun = { id: number; startedAt: string; endedAt: string | null }

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number; hasMore: boolean }

export type Machine = {
  id: number
  code: string
  name: string
  typeId: number | null
  type: string | null
  location: string | null
  model: string | null
  serialNumber: string | null
  status: MachineStatus
  nextMaintenanceDate: string | null
  maintenanceDue: boolean
  runningWorkOrderId: number | null
  /** Makineye takılı IoT cihazı. */
  deviceId: string | null
  createdAt: string
}

/** Makine tipi veya ürün kategorisi. */
export type Definition = { id: number; name: string; usageCount: number }

export type MachineStatusChange = {
  id: number
  status: MachineStatus
  category: StopCategory | null
  reason: string | null
  startedAt: string
  endedAt: string | null
}

export type MachineStatusSummary = {
  days: number
  activeSeconds: number
  passiveSeconds: number
  maintenanceSeconds: number
}

export type Product = {
  id: number
  stockCode: string
  name: string
  categoryId: number | null
  category: string | null
  unit: ProductUnit
  description: string | null
  unitProductionSeconds: number
  isActive: boolean
  createdAt: string
}

export type WorkOrder = {
  id: number
  machineId: number
  machineCode: string
  machineName: string
  productId: number
  productStockCode: string
  productName: string
  productUnit: ProductUnit
  unitProductionSeconds: number
  priority: WorkOrderPriority
  dueDate: string | null
  isOverdue: boolean
  note: string | null
  targetQuantity: number
  producedQuantity: number
  scrapQuantity: number
  status: WorkOrderStatus
  isPaused: boolean
  shortCloseReason: string | null
  assignedToId: number | null
  assignedToName: string | null
  createdByName: string | null
  createdAt: string
  startedAt: string | null
  completedAt: string | null
  cancelledAt: string | null
}

export type ProductionRecord = {
  id: number
  quantity: number
  scrapQuantity: number
  scrapReason: ScrapReason | null
  operatorName: string | null
  recordedAt: string
  voidedAt: string | null
  canVoid: boolean
}

export type Dashboard = {
  totalOrders: number
  pendingOrders: number
  activeOrders: number
  completedOrders: number
  cancelledOrders: number
  overdueOrders: number
  machinesDueForMaintenance: number
  targetQuantity: number
  producedQuantity: number
}

export type MachineBoardItem = {
  id: number
  code: string
  name: string
  typeId: number | null
  location: string | null
  status: MachineStatus
  stopCategory: StopCategory | null
  stoppedAt: string | null
  workOrderId: number | null
  productName: string | null
  producedQuantity: number | null
  targetQuantity: number | null
}

/** Cihazın ölçtüğü durum; insanların kayda geçirdiği MachineStatus'tan ayrıdır. */
export type DeviceState = 'Idle' | 'Running' | 'Fault'

export type LiveMachine = {
  id: number
  code: string
  name: string
  typeId: number | null
  type: string | null
  location: string | null
  deviceId: string
  status: MachineStatus
  workOrderId: number | null
  /** Son 30 saniyede haber alındı mı? */
  connected: boolean
  clockError: boolean
  receivedAt: string | null
  at: string | null
  state: DeviceState | null
  stateSince: string | null
  /** Cihazın bugüne kadar saydığı toplam parça, fire dahil. */
  counter: number | null
  faultCode: string | null
  temperature: number | null
  current: number | null
}

export type Live = { receiving: boolean; now: string; machines: LiveMachine[] }

export type LiveDetail = {
  now: string
  machine: LiveMachine
  /** Son 24 saatte sayılan parça. */
  counted: number
  points: { at: string; temperature: number | null; current: number | null }[]
}

/** Oranlar 0–1 arasıdır; o dönemde çalışma yoksa null. */
export type Metrics = {
  quantity: number
  scrapQuantity: number
  runSeconds: number
  stopSeconds: number
  plannedStopSeconds: number
  idleSeconds: number
  availability: number | null
  performance: number | null
  quality: number | null
  oee: number | null
}

export type Report = {
  from: string
  to: string
  total: Metrics
  previous: Metrics
  days: { date: string; metrics: Metrics }[]
  shifts: { shift: number; name: string; metrics: Metrics }[]
  machines: { id: number; code: string; name: string; metrics: Metrics }[]
  products: { id: number; stockCode: string; name: string; quantity: number; scrapQuantity: number }[]
  scrapReasons: { reason: ScrapReason; quantity: number }[]
  stops: { category: StopCategory; seconds: number }[]
}

export type OperatorReport = {
  userId: number
  name: string
  quantity: number
  scrapQuantity: number
  standardHours: number
  shifts: number
  standardHoursPerShift: number
}

export type ShiftOption = { no: number; name: string; start: string; end: string }
