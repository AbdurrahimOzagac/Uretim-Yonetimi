import type {
  AuditAction, AuditSubject, MachineStatus, ProductUnit, Role, ScrapReason, StopCategory, WorkOrderPriority, WorkOrderStatus,
} from '../api/types.ts'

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

export const productActivityLabels = { true: 'Aktif', false: 'Pasif' }

export const productUnitLabels: Record<ProductUnit, string> = { Piece: 'adet', Set: 'takım', Package: 'paket', Box: 'kutu' }

/** Acilden düşüğe. */
export const priorityLabels: Record<WorkOrderPriority, string> = { Urgent: 'Acil', High: 'Yüksek', Normal: 'Normal', Low: 'Düşük' }

export const scrapReasonLabels: Record<ScrapReason, string> = {
  Material: 'Malzeme hatası',
  MachineFault: 'Makine arızası',
  Setup: 'Ayar',
  OperatorError: 'Operatör hatası',
  OutOfTolerance: 'Ölçü dışı',
  Other: 'Diğer',
}

export const stopCategoryLabels: Record<StopCategory, string> = {
  Breakdown: 'Arıza',
  PlannedMaintenance: 'Planlı bakım',
  Setup: 'Ayar',
  Material: 'Malzeme bekleme',
  NoStaff: 'Personel yok',
  OutOfUse: 'Kullanım dışı',
  Other: 'Diğer',
}

export const roleLabels: Record<Role, string> = {
  Operator: 'Operatör',
  ShiftLead: 'Vardiya amiri',
  Planner: 'Planlama',
  Maintenance: 'Bakım',
  Management: 'Yönetim',
  Admin: 'Sistem yöneticisi',
}

export const auditSubjectLabels: Record<AuditSubject, string> = { WorkOrder: 'İş emri', Machine: 'Makine', Product: 'Ürün', User: 'Kullanıcı', MachineType: 'Makine tipi', ProductCategory: 'Kategori' }

export const auditActionLabels: Record<AuditAction, string> = {
  Created: 'Oluşturdu',
  Updated: 'Düzenledi',
  Started: 'Başlattı',
  Paused: 'Duraklattı',
  FaultReported: 'Arıza bildirdi',
  ShortClosed: 'Eksik kapattı',
  Cancelled: 'İptal etti',
  Assigned: 'Atamayı değiştirdi',
  ProductionVoided: 'Üretim girişini geri aldı',
  StatusChanged: 'Durumunu değiştirdi',
  PasswordReset: 'Şifresini sıfırladı',
  PasswordChanged: 'Şifresini değiştirdi',
  Deleted: 'Sildi',
}

const numberFormat = new Intl.NumberFormat('tr-TR')
const dateFormat = new Intl.DateTimeFormat('tr-TR', { dateStyle: 'medium', timeStyle: 'short' })

export const formatNumber = (value: number) => numberFormat.format(value)
export const formatDate = (value: string | null) => (value ? dateFormat.format(new Date(value)) : '—')

// "2026-12-31" saat içermez; UTC sayılırsa batıdaki saat dilimlerinde bir gün geri kayar.
const parseDay = (value: string) => new Date(`${value}T00:00:00`)
const dayFormat = new Intl.DateTimeFormat('tr-TR', { dateStyle: 'medium' })
const shortDayFormat = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'short' })

export const formatDay = (value: string | null) => (value ? dayFormat.format(parseDay(value)) : '—')
/** Zaman damgasının yalnızca günü. */
export const formatDayOf = (timestamp: string) => dayFormat.format(new Date(timestamp))
export const formatShortDay = (value: string) => shortDayFormat.format(parseDay(value))

/** Bugünden `offset` gün sonrası, tarih kutusunun beklediği biçimde (2026-12-31). */
export function dayFromToday(offset = 0) {
  const date = new Date()
  date.setDate(date.getDate() + offset)
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

const timeFormat = new Intl.DateTimeFormat('tr-TR', { timeStyle: 'short' })
export const formatTime = (value: string) => timeFormat.format(new Date(value))

const rateFormat = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 1 })
export const formatDecimal = (value: number) => rateFormat.format(value)
export const formatRate = (part: number, whole: number) => `%${rateFormat.format(whole > 0 ? (part / whole) * 100 : 0)}`

/** 0–1 arası oran; hesaplanamıyorsa çizgi. */
export const formatPercent = (ratio: number | null) => (ratio === null ? '—' : `%${rateFormat.format(ratio * 100)}`)

/** Aşağı yuvarlanır: 999/1000 üretim %100 görünmemelidir. */
export const percent = (produced: number, target: number) =>
  target > 0 ? Math.floor((produced / target) * 100) : 0

/** Birçok makinenin toplam süresi; gün yazmak burada yanıltıcı olurdu. */
export const formatHours = (seconds: number) =>
  seconds < 7200 ? formatDuration(seconds) : `${formatNumber(Math.round(seconds / 3600))} sa`

export function formatDuration(totalSeconds: number) {
  if (totalSeconds < 60) return `${formatNumber(Math.ceil(totalSeconds))} sn`
  const minutes = Math.round(totalSeconds / 60)
  if (minutes < 60) return `${minutes} dk`
  const hours = Math.floor(minutes / 60)
  if (hours >= 48) return `${formatNumber(Math.floor(hours / 24))} gün ${hours % 24} sa`
  return minutes % 60 === 0 ? `${formatNumber(hours)} sa` : `${formatNumber(hours)} sa ${minutes % 60} dk`
}
