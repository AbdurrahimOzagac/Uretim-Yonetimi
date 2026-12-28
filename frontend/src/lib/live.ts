import type { LiveMachine } from '../api/types.ts'

/** Cihaz 10 saniyede bir ölçer; ekran bundan biraz sık yenilenir. */
export const liveInterval = 5000

/** Önce ilgilenilmesi gerekenler. Renk tek başına anlam taşımaz, adı her yerde yazar. */
export const liveViews = {
  fault: { label: 'Arıza', tile: 'border-red-600 bg-red-600 text-white' },
  offline: { label: 'Bağlantı yok', tile: 'border-dashed border-slate-400 bg-white text-slate-600' },
  clock: { label: 'Cihaz saati hatalı', tile: 'border-amber-400 bg-amber-300 text-amber-950' },
  idle: { label: 'Boşta', tile: 'border-slate-300 bg-slate-200 text-slate-700' },
  running: { label: 'Çalışıyor', tile: 'border-emerald-600 bg-emerald-100 text-emerald-950' },
}
export type LiveView = keyof typeof liveViews
export const liveOrder = Object.keys(liveViews) as LiveView[]

// Bağlantısı kopan makinenin son durumu artık bilinmiyor; "çalışıyor" görünmesi yanıltırdı.
export const viewOf = (machine: LiveMachine): LiveView =>
  !machine.connected ? 'offline'
  : machine.clockError || machine.state === null ? 'clock'
  : machine.state === 'Fault' ? 'fault'
  : machine.state === 'Running' ? 'running'
  : 'idle'

/** Cihazın ölçtüğü ile insanların kaydı çelişiyorsa kayıtta ne yazdığı. */
export function conflictOf(machine: LiveMachine): string | null {
  const view = viewOf(machine)
  if (view === 'running' && machine.status === 'Maintenance') return 'Kayıtta bakımda'
  if (view === 'running' && machine.status === 'Passive') return 'Kayıtta pasif'
  if (view === 'running' && !machine.workOrderId) return 'Kayıtta işi yok'
  if (view === 'fault' && machine.workOrderId) return 'Kayıtta işi sürüyor'
  if (view === 'fault' && machine.status === 'Active') return 'Kayıtta aktif'
  return null
}

export const secondsSince = (from: string, now: string) => Math.max(0, (Date.parse(now) - Date.parse(from)) / 1000)
