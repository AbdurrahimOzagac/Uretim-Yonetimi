import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client.ts'
import type { Live, LiveMachine } from '../api/types.ts'
import { Card, FilterSelect, PageHeader, QueryView, SearchInput } from '../components/ui.tsx'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { formatDecimal, formatDuration, formatNumber } from '../lib/format.ts'
import { conflictOf, liveInterval, liveOrder, liveViews, secondsSince, viewOf, type LiveView } from '../lib/live.ts'
import { locationOptions, sortLocations } from '../lib/locations.ts'
import { usePermissions } from '../lib/session.ts'
import { sortRows } from '../lib/sorting.ts'
import { useListParams } from '../lib/useListParams.ts'

const firstShown = 60

// Seçilmezse önce sorunlular gelir.
const orders = { code: 'Koda göre', hot: 'En sıcak üstte', current: 'En yüksek akım üstte', longest: 'Durumu en uzun süren üstte' }

/** Bağlantısı kopan makinenin son değerleri eskidir; ölçüme göre sıralamada sona kalır. */
function inOrder(machines: LiveMachine[], order: string) {
  const known = (value: (m: LiveMachine) => number | null) => (m: LiveMachine) => (viewOf(m) === 'offline' ? null : value(m))
  switch (order) {
    case 'code': return sortRows(machines, (m) => m.code, false)
    case 'hot': return sortRows(machines, known((m) => m.temperature), true)
    case 'current': return sortRows(machines, known((m) => m.current), true)
    case 'longest': return sortRows(machines, known((m) => (m.stateSince ? Date.parse(m.stateSince) : null)), false)
    default: return sortRows(machines, (m) => liveOrder.indexOf(viewOf(m)), false)
  }
}

export default function LivePage() {
  const live = useQuery({ queryKey: ['live'], queryFn: () => api.get<Live>('/live'), refetchInterval: liveInterval })
  return (
    <>
      <PageHeader title="Canlı İzleme" />
      <QueryView query={live}>{(data) => <Board live={data} stale={live.isError} />}</QueryView>
    </>
  )
}

function Board({ live, stale }: { live: Live; stale: boolean }) {
  const { get, setFilter } = useListParams({ sort: 'code', desc: false }, ['code'])
  const types = useDefinitions('machine-types')
  const can = usePermissions()
  const [limit, setLimit] = useState(firstShown)

  if (live.machines.length === 0)
    return (
      <Card className="p-10 text-center text-sm text-slate-600">
        Henüz cihaz bağlı makine yok.
        {can('ManageMachines') && ' Makineler sayfasında makineyi düzenleyip IoT cihaz numarasını yazın.'}
      </Card>
    )

  const search = get('search').toLocaleLowerCase('tr')
  const view = (get('state') in liveViews ? get('state') : '') as LiveView | ''
  const inScope = live.machines.filter((machine) =>
    (!get('type') || String(machine.typeId) === get('type')) && (!get('location') || machine.location === get('location')) && `${machine.code} ${machine.name}`.toLocaleLowerCase('tr').includes(search))
  const order = get('order') in orders ? get('order') : ''
  const shown = inOrder(inScope.filter((machine) => !view || viewOf(machine) === view), order)

  return (
    <>
      {!live.receiving && !stale && (
        <p role="alert" className="mb-4 rounded-md bg-red-50 px-4 py-3 text-sm text-red-800">
          Cihazlardan veri alınamıyor: MQTT sunucusuna bağlanılamadı. Aşağıdakiler alınan son bilgilerdir.
        </p>
      )}
      <div className="mb-4 grid grid-cols-2 gap-3 sm:grid-cols-3 lg:auto-cols-fr lg:grid-flow-col lg:grid-cols-none">
        {liveOrder.map((key) => {
          const count = inScope.filter((machine) => viewOf(machine) === key).length
          // Nadir görülen durum yalnızca olduğunda yer kaplar.
          if (key === 'clock' && count === 0 && view !== key) return null
          return (
            <button key={key} type="button" aria-pressed={view === key} onClick={() => setFilter('state', view === key ? '' : key)}
              className={`cursor-pointer rounded-xl border bg-white px-4 py-3 text-left shadow-xs outline-offset-2 hover:border-slate-400 focus-visible:outline-2 focus-visible:outline-blue-600 ${view === key ? 'border-slate-900 ring-1 ring-slate-900' : 'border-slate-200/80'}`}>
              <span className="flex items-center gap-2 text-sm text-slate-600">
                <span aria-hidden="true" className={`size-3 rounded-sm border ${liveViews[key].tile}`} />
                {liveViews[key].label}
              </span>
              <span className="mt-1 block text-2xl font-semibold tabular-nums">{formatNumber(count)}</span>
            </button>
          )
        })}
      </div>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <SearchInput label="Kod veya ad ara" value={get('search')} onChange={(value) => setFilter('search', value)} />
        <FilterSelect label="Tip filtresi" all="Tüm tipler" options={toOptions(types.data)} value={get('type')} onChange={(value) => setFilter('type', value)} />
        <FilterSelect label="Konum filtresi" all="Tüm konumlar" options={locationOptions(sortLocations(live.machines.map((m) => m.location)))} value={get('location')} onChange={(value) => setFilter('location', value)} />
        <FilterSelect label="Sıralama" all="Önce sorunlular" options={orders} value={order} onChange={(value) => setFilter('order', value)} />
      </div>
      {shown.length === 0 && <Card className="p-10 text-center text-sm text-slate-500">Bu filtrelere uyan makine yok.</Card>}
      <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
        {shown.slice(0, limit).map((machine) => <li key={machine.id}><Tile machine={machine} now={live.now} /></li>)}
      </ul>
      {shown.length > limit && (
        <button type="button" onClick={() => setLimit(limit + 120)}
          className="mt-4 w-full cursor-pointer rounded-lg border border-slate-300 bg-white py-2.5 text-sm font-medium text-slate-700 hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-blue-600">
          Daha fazla göster ({formatNumber(shown.length - limit)} makine)
        </button>
      )}
    </>
  )
}

function Tile({ machine, now }: { machine: LiveMachine; now: string }) {
  const view = viewOf(machine)
  const conflict = conflictOf(machine)
  const since = view === 'offline' ? machine.receivedAt : machine.stateSince
  return (
    <Link to={`/live/${machine.id}`}
      className="flex h-full flex-col rounded-xl border border-slate-200/80 bg-white p-4 shadow-xs outline-offset-2 hover:border-slate-400 focus-visible:outline-2 focus-visible:outline-blue-600">
      <span className="flex items-start justify-between gap-2">
        <span className="min-w-0">
          <span className="block font-semibold">{machine.code}</span>
          <span className="block truncate text-sm text-slate-500">{machine.name}</span>
        </span>
        <span className={`rounded-full border px-2.5 py-0.5 text-xs font-medium whitespace-nowrap ${liveViews[view].tile}`}>{liveViews[view].label}</span>
      </span>
      <span className="mt-1 min-h-5 text-xs text-slate-500">
        {view === 'fault' && machine.faultCode && <strong className="font-semibold text-red-700">{machine.faultCode} · </strong>}
        {view === 'offline' && !since ? 'Cihazdan hiç veri gelmedi' : since && `${formatDuration(secondsSince(since, now))}${view === 'offline' ? ' önce haber alındı' : ''}`}
      </span>
      <dl className={`mt-3 grid grid-cols-3 gap-2 text-sm ${view === 'offline' ? 'opacity-50' : ''}`}>
        <Value label="Sayaç" value={machine.counter === null ? '—' : formatNumber(machine.counter)} />
        <Value label="Sıcaklık" value={machine.temperature === null ? '—' : `${formatDecimal(machine.temperature)} °C`} />
        <Value label="Akım" value={machine.current === null ? '—' : `${formatDecimal(machine.current)} A`} />
      </dl>
      {conflict && <span className="mt-3 rounded-md bg-amber-50 px-2.5 py-1 text-xs text-amber-950">{conflict}</span>}
    </Link>
  )
}

const Value = ({ label, value }: { label: string; value: string }) => (
  <div><dt className="text-xs text-slate-500">{label}</dt><dd className="font-medium whitespace-nowrap tabular-nums">{value}</dd></div>
)
