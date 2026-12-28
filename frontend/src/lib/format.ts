import type { MachineStatus, WorkOrderStatus } from '../api/types.ts'

export const machineStatusLabels: Record<MachineStatus, string> = {
  Active: 'Aktif',
  Passive: 'Pasif',
  Maintenance: 'Bakımda',
}

export const workOrderStatusLabels: Record<WorkOrderStatus, string> = {
  Pending: 'Bekliyor',
  InProgress: 'Devam ediyor',
  Completed: 'Tamamlandı',
  Cancelled: 'İptal edildi',
}

const numberFormat = new Intl.NumberFormat('tr-TR')
const dateFormat = new Intl.DateTimeFormat('tr-TR', { dateStyle: 'medium', timeStyle: 'short' })

export const formatNumber = (value: number) => numberFormat.format(value)
export const formatDate = (value: string | null) => (value ? dateFormat.format(new Date(value)) : '—')

/** Aşağı yuvarlanır: 999/1000 üretim %100 görünmemelidir. */
export const percent = (produced: number, target: number) =>
  target > 0 ? Math.floor((produced / target) * 100) : 0

export function formatDuration(totalSeconds: number) {
  if (totalSeconds < 60) return `${formatNumber(Math.ceil(totalSeconds))} sn`
  const minutes = Math.round(totalSeconds / 60)
  if (minutes < 60) return `${minutes} dk`
  const hours = Math.floor(minutes / 60)
  return minutes % 60 === 0 ? `${formatNumber(hours)} sa` : `${formatNumber(hours)} sa ${minutes % 60} dk`
}
