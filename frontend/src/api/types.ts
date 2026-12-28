export type MachineStatus = 'Active' | 'Passive' | 'Maintenance'
export type WorkOrderStatus = 'Pending' | 'InProgress' | 'Completed' | 'Cancelled'

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number }

export type Machine = { id: number; code: string; name: string; status: MachineStatus; createdAt: string }

export type Product = {
  id: number
  stockCode: string
  name: string
  unitProductionSeconds: number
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
  unitProductionSeconds: number
  targetQuantity: number
  producedQuantity: number
  status: WorkOrderStatus
  createdAt: string
  startedAt: string | null
  completedAt: string | null
  cancelledAt: string | null
}

export type ProductionRecord = { id: number; quantity: number; recordedAt: string }

export type Dashboard = {
  totalOrders: number
  pendingOrders: number
  activeOrders: number
  completedOrders: number
  cancelledOrders: number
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
