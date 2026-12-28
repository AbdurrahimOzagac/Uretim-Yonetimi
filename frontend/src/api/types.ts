export type MachineStatus = 'Active' | 'Passive' | 'Maintenance'
export type MachineType = 'Press' | 'Cnc' | 'Lathe' | 'Milling' | 'Welding' | 'Assembly' | 'Other'
export type ProductUnit = 'Piece' | 'Set' | 'Package' | 'Box'
export type WorkOrderStatus = 'Pending' | 'InProgress' | 'Completed' | 'Cancelled'
export type WorkOrderPriority = 'Low' | 'Normal' | 'High' | 'Urgent'
export type ScrapReason = 'Material' | 'MachineFault' | 'Setup' | 'OperatorError' | 'OutOfTolerance' | 'Other'

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number }

export type Machine = {
  id: number
  code: string
  name: string
  type: MachineType
  location: string | null
  model: string | null
  serialNumber: string | null
  status: MachineStatus
  nextMaintenanceDate: string | null
  maintenanceDue: boolean
  runningWorkOrderId: number | null
  createdAt: string
}

export type MachineStatusChange = {
  id: number
  status: MachineStatus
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
  topMachines: {
    machineId: number
    machineCode: string
    machineName: string
    targetQuantity: number
    producedQuantity: number
  }[]
}

export type ProductionReport = {
  from: string
  to: string
  quantity: number
  scrapQuantity: number
  days: { date: string; quantity: number; scrapQuantity: number }[]
  scrapReasons: { reason: ScrapReason; quantity: number }[]
}
