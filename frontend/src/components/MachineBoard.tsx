import { useState } from 'react'
import { Link } from 'react-router'
import type { MachineBoardItem } from '../api/types.ts'
import { formatDuration, formatNumber, percent, stopCategoryLabels } from '../lib/format.ts'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { locationOptions, sortLocations } from '../lib/locations.ts'
import { Card, FilterSelect } from './ui.tsx'

// Önce ilgilenilmesi gerekenler: duranlar en başta, kullanım dışı olanlar en sondadır.
const states = {
  stopped: { label: 'Duruyor', tile: 'border-red-600 bg-red-600 text-white' },
  planned: { label: 'Planlı bakım', tile: 'border-amber-400 bg-amber-300 text-amber-950' },
  idle: { label: 'İşi yok', tile: 'border-slate-300 bg-slate-200 text-slate-700' },
  running: { label: 'Çalışıyor', tile: 'border-emerald-600 bg-emerald-100 text-emerald-950' },
  unused: { label: 'Kullanım dışı', tile: 'border-dashed border-slate-300 bg-white text-slate-500' },
}
type State = keyof typeof states
const order = Object.keys(states) as State[]

const stateOf = (machine: MachineBoardItem): State =>
  machine.stopCategory === 'OutOfUse' ? 'unused'
  : machine.stopCategory === 'PlannedMaintenance' ? 'planned'
  : machine.status !== 'Active' ? 'stopped'
  : machine.workOrderId ? 'running'
  : 'idle'

const stoppedFor = (machine: MachineBoardItem) =>
  machine.stoppedAt ? formatDuration(Math.max(0, (Date.now() - Date.parse(machine.stoppedAt)) / 1000)) : ''

const describe = (machine: MachineBoardItem) =>
  [
    `${machine.code} · ${machine.name}`,
    machine.stopCategory ? `${stopCategoryLabels[machine.stopCategory]}, ${stoppedFor(machine)}` : states[stateOf(machine)].label,
    machine.workOrderId && `#${machine.workOrderId} ${machine.productName}: ${formatNumber(machine.producedQuantity!)} / ${formatNumber(machine.targetQuantity!)}`,
  ].filter(Boolean).join('\n')

/** Bütün makinelerin şu anki hâli. Az makinede ayrıntılı, çok makinede sıkışık kutular kullanılır. */
export default function MachineBoard({ machines: every }: { machines: MachineBoardItem[] }) {
  const [type, setType] = useState('')
  const [location, setLocation] = useState('')
  const types = useDefinitions('machine-types')
  const machines = every.filter((machine) => (!type || String(machine.typeId) === type) && (!location || machine.location === location))
  const [only, setOnly] = useState<State | null>(null)
  const sorted = [...machines].sort((a, b) => order.indexOf(stateOf(a)) - order.indexOf(stateOf(b)))
  const shown = sorted.filter((machine) => !only || stateOf(machine) === only)
  // Filtreye göre değil toplam sayıya göre: filtre seçince kutuların biçimi değişmesin.
  const detailed = every.length <= 40
  const stopped = machines
    .filter((machine) => stateOf(machine) === 'stopped')
    .sort((a, b) => Date.parse(a.stoppedAt ?? '') - Date.parse(b.stoppedAt ?? ''))

  return (
    <div className="grid gap-4 xl:grid-cols-[1fr_20rem]">
      <Card className="min-w-0 p-5">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <h2 className="flex items-center gap-2 font-semibold">
            <span aria-hidden="true" className="size-2 animate-pulse rounded-full bg-emerald-500" /> Makineler şu anda
          </h2>
          <div className="flex flex-wrap gap-2 text-xs">
            {order.map((state) => {
              const count = machines.filter((machine) => stateOf(machine) === state).length
              return count > 0 && (
                <button key={state} type="button" aria-pressed={only === state} onClick={() => setOnly(only === state ? null : state)}
                  className={`flex cursor-pointer items-center gap-1.5 rounded-full border px-2.5 py-1 focus-visible:outline-2 focus-visible:outline-blue-600 ${only === state ? 'border-slate-900 bg-slate-900 text-white' : 'border-slate-200 hover:bg-slate-50'}`}>
                  <span aria-hidden="true" className={`size-2.5 rounded-sm border ${states[state].tile}`} />
                  {states[state].label} <strong>{formatNumber(count)}</strong>
                </button>
              )
            })}
          </div>
        </div>
        {every.length > 0 && (
          <div className="mb-4 flex flex-wrap gap-2">
            <FilterSelect label="Makine tipi filtresi" all="Tüm tipler" options={toOptions(types.data)} value={type} onChange={setType} />
            <FilterSelect label="Konum filtresi" all="Tüm konumlar" options={locationOptions(sortLocations(every.map((m) => m.location)))} value={location} onChange={setLocation} />
          </div>
        )}
        {machines.length === 0 && <p className="py-10 text-center text-sm text-slate-500">{every.length === 0 ? 'Henüz makine yok.' : 'Bu filtrelere uyan makine yok.'}</p>}
        <ul className={detailed ? 'grid gap-2 sm:grid-cols-2 lg:grid-cols-3' : 'grid max-h-72 grid-cols-[repeat(auto-fill,minmax(3.5rem,1fr))] content-start gap-1 overflow-y-auto p-0.5 text-center'}>
          {shown.map((machine) => (
            <li key={machine.id}>
              <Link to={machine.workOrderId ? `/work-orders/${machine.workOrderId}` : `/machines/${machine.id}`} title={describe(machine)} aria-label={describe(machine)}
                className={`block rounded-md border outline-offset-1 hover:brightness-95 focus-visible:outline-2 focus-visible:outline-blue-600 ${states[stateOf(machine)].tile} ${detailed ? 'h-full px-3 py-2 text-sm' : 'px-1.5 py-1 text-[11px] font-medium tabular-nums'}`}>
                {detailed ? (
                  <>
                    <span className="font-semibold">{machine.code}</span> {machine.name}
                    <span className="block truncate text-xs">
                      {machine.stopCategory ? `${stopCategoryLabels[machine.stopCategory]} · ${stoppedFor(machine)}`
                        : machine.workOrderId ? `${machine.productName} · %${percent(machine.producedQuantity!, machine.targetQuantity!)}`
                        : 'İşi yok'}
                    </span>
                  </>
                ) : machine.code}
              </Link>
            </li>
          ))}
        </ul>
      </Card>
      <Card className="p-5">
        <h2 className="font-semibold">En uzun duranlar</h2>
        {stopped.length === 0 ? <p className="mt-3 text-sm text-slate-500">Şu anda duran makine yok.</p> : (
          <ul className="mt-3 divide-y divide-slate-100 text-sm">
            {stopped.slice(0, 6).map((machine) => (
              <li key={machine.id} className="flex items-baseline justify-between gap-3 py-2.5">
                <span className="min-w-0">
                  <Link to={`/machines/${machine.id}`} className="font-medium text-blue-700 hover:underline">{machine.code}</Link>
                  <span className="block truncate text-slate-600">{machine.stopCategory && stopCategoryLabels[machine.stopCategory]}</span>
                </span>
                <span className="font-semibold whitespace-nowrap tabular-nums">{stoppedFor(machine)}</span>
              </li>
            ))}
          </ul>
        )}
      </Card>
    </div>
  )
}
