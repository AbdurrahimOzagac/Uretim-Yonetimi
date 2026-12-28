import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { Bar, BarChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { api } from '../api/client.ts'
import type { Dashboard, Paged, ProductionReport, WorkOrder } from '../api/types.ts'
import { Button, Card, PageHeader, Progress, QueryView, Table } from '../components/ui.tsx'
import WorkOrderTable from '../components/WorkOrderTable.tsx'
import { dayFromToday, formatDay, formatNumber, formatRate, formatShortDay, percent, scrapReasonLabels } from '../lib/format.ts'

const refetchInterval = 30_000
const axis = { stroke: '#64748b', tickLine: false, axisLine: false, fontSize: 12 }

export default function DashboardPage() {
  const dashboard = useQuery({
    queryKey: ['dashboard'],
    queryFn: () => api.get<Dashboard>('/dashboard'),
    refetchInterval,
  })
  return (
    <>
      <PageHeader title="Dashboard" />
      <QueryView query={dashboard}>
        {(data) => (
          <>
            <Summary data={data} />
            <MachineChart machines={data.topMachines} />
          </>
        )}
      </QueryView>
      <ProductionTrend />
      <ActiveOrders />
    </>
  )
}

function Summary({ data }: { data: Dashboard }) {
  const tiles: [string, number, string][] = [
    ['Toplam iş emri', data.totalOrders, '/work-orders'],
    ['Devam eden', data.activeOrders, '/work-orders?status=InProgress'],
    ['Tamamlanan', data.completedOrders, '/work-orders?status=Completed'],
    ['Bekleyen', data.pendingOrders, '/work-orders?status=Pending'],
    ['İptal edilen', data.cancelledOrders, '/work-orders?status=Cancelled'],
  ]
  return (
    <>
      <div className="mb-4 grid gap-4 empty:hidden sm:grid-cols-2">
        {data.overdueOrders > 0 && (
          <Link to="/work-orders?overdue=true&sort=dueDate&desc=false" className="rounded-lg bg-red-50 px-4 py-3 text-sm text-red-900 hover:bg-red-100">
            <strong>{formatNumber(data.overdueOrders)} iş emri gecikti.</strong> Listeyi aç →
          </Link>
        )}
        {data.machinesDueForMaintenance > 0 && (
          <Link to="/machines?maintenanceDue=true&sort=nextMaintenanceDate&desc=false" className="rounded-lg bg-amber-50 px-4 py-3 text-sm text-amber-950 hover:bg-amber-100">
            <strong>{formatNumber(data.machinesDueForMaintenance)} makinenin bakım zamanı geldi.</strong> Listeyi aç →
          </Link>
        )}
      </div>
      <div className="grid grid-cols-2 gap-4 md:grid-cols-5">
        {tiles.map(([label, value, to]) => (
          <Link key={label} to={to} className="rounded-lg border border-slate-200 bg-white p-4 first:col-span-2 md:first:col-span-1 hover:border-slate-400">
            <div className="text-sm text-slate-600">{label}</div>
            <div className="mt-1 text-2xl font-semibold">{formatNumber(value)}</div>
          </Link>
        ))}
      </div>
      <Card className="mt-4 p-5">
        <div className="mb-3 flex flex-wrap items-baseline justify-between gap-2">
          <h2 className="font-semibold">Hedef ve gerçekleşen üretim</h2>
          <span className="text-2xl font-semibold">%{percent(data.producedQuantity, data.targetQuantity)}</span>
        </div>
        <Progress produced={data.producedQuantity} target={data.targetQuantity} />
        <p className="mt-2 text-xs text-slate-500">İptal edilen iş emirleri dahil değildir.</p>
      </Card>
    </>
  )
}

function MachineChart({ machines }: { machines: Dashboard['topMachines'] }) {
  const rows = machines.map((m) => ({
    code: m.machineCode,
    name: m.machineName,
    produced: m.producedQuantity,
    remaining: m.targetQuantity - m.producedQuantity,
  }))
  return (
    <Card className="mt-4 p-5">
      <h2 className="font-semibold">Makine bazlı üretim</h2>
      <p className="mb-4 text-sm text-slate-600">En çok üreten 10 makine, adet. Çubuğun tamamı hedefi gösterir.</p>
      {rows.length === 0 ? (
        <p className="py-10 text-center text-sm text-slate-500">Henüz üretim yok.</p>
      ) : (
        <>
          <ResponsiveContainer width="100%" height={rows.length * 36 + 70}>
            <BarChart data={rows} layout="vertical" margin={{ right: 24 }} accessibilityLayer>
              <CartesianGrid horizontal={false} stroke="#e2e8f0" />
              <XAxis type="number" allowDecimals={false} tickFormatter={formatNumber} {...axis} />
              <YAxis type="category" dataKey="code" width={110} {...axis} />
              <Tooltip
                cursor={{ fill: '#f1f5f9' }}
                formatter={(value) => `${formatNumber(Number(value))} adet`}
                labelFormatter={(code) => `${code} · ${rows.find((row) => row.code === code)?.name ?? ''}`}
                itemStyle={{ color: '#0f172a' }}
              />
              <Legend formatter={(label) => <span className="text-sm text-slate-700">{label}</span>} />
              <Bar dataKey="produced" name="Gerçekleşen" stackId="a" fill="#2563eb" barSize={16} isAnimationActive={false} />
              <Bar dataKey="remaining" name="Hedefe kalan" stackId="a" fill="#cbd5e1" barSize={16} isAnimationActive={false} />
            </BarChart>
          </ResponsiveContainer>
          <details className="mt-3 text-sm">
            <summary className="cursor-pointer text-slate-600">Tablo olarak göster</summary>
            <Table headers={['Makine', 'Gerçekleşen', 'Hedef', 'Oran']}>
              {machines.map((m) => (
                <tr key={m.machineId}>
                  <td>{m.machineCode} · {m.machineName}</td>
                  <td className="tabular-nums">{formatNumber(m.producedQuantity)}</td>
                  <td className="tabular-nums">{formatNumber(m.targetQuantity)}</td>
                  <td className="tabular-nums">%{percent(m.producedQuantity, m.targetQuantity)}</td>
                </tr>
              ))}
            </Table>
          </details>
        </>
      )}
    </Card>
  )
}

const ranges = [7, 30, 90]

function ProductionTrend() {
  const [range, setRange] = useState(() => ({ from: dayFromToday(-29), to: dayFromToday() }))
  const report = useQuery({
    queryKey: ['production-report', range],
    queryFn: () => api.get<ProductionReport>('/dashboard/production', range),
    placeholderData: keepPreviousData,
    refetchInterval,
  })
  const dateClass = 'rounded-md border border-slate-300 bg-white px-2 py-1.5 text-sm'
  return (
    <Card className="mt-4 p-5">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <h2 className="font-semibold">Günlük üretim ve fire</h2>
        <div className="flex flex-wrap items-center gap-2">
          {ranges.map((days) => {
            const from = dayFromToday(1 - days)
            const selected = range.from === from && range.to === dayFromToday()
            return (
              <Button
                key={days}
                variant={selected ? 'primary' : 'secondary'}
                aria-pressed={selected}
                className="whitespace-nowrap"
                onClick={() => setRange({ from, to: dayFromToday() })}
              >
                Son {days} gün
              </Button>
            )
          })}
          <input type="date" aria-label="Başlangıç" className={dateClass} value={range.from} onChange={(e) => setRange({ ...range, from: e.target.value })} />
          <input type="date" aria-label="Bitiş" className={dateClass} value={range.to} onChange={(e) => setRange({ ...range, to: e.target.value })} />
        </div>
      </div>
      <QueryView query={report}>{(data) => <TrendChart data={data} />}</QueryView>
    </Card>
  )
}

function TrendChart({ data }: { data: ProductionReport }) {
  const total = data.quantity + data.scrapQuantity
  if (total === 0) return <p className="py-10 text-center text-sm text-slate-500">Bu tarihlerde üretim yok.</p>
  return (
    <>
      <div className="mb-4 flex flex-wrap gap-x-8 gap-y-2 text-sm text-slate-600">
        <span>Sağlam <strong className="text-lg text-slate-900">{formatNumber(data.quantity)}</strong></span>
        <span>Fire <strong className="text-lg text-slate-900">{formatNumber(data.scrapQuantity)}</strong></span>
        <span>Fire oranı <strong className="text-lg text-slate-900">{formatRate(data.scrapQuantity, total)}</strong></span>
      </div>
      <ResponsiveContainer width="100%" height={280}>
        <BarChart data={data.days} accessibilityLayer>
          <CartesianGrid vertical={false} stroke="#e2e8f0" />
          <XAxis dataKey="date" tickFormatter={formatShortDay} minTickGap={24} {...axis} />
          <YAxis allowDecimals={false} tickFormatter={formatNumber} width={80} {...axis} />
          <Tooltip
            cursor={{ fill: '#f1f5f9' }}
            formatter={(value) => formatNumber(Number(value))}
            labelFormatter={(date) => formatDay(String(date))}
            itemStyle={{ color: '#0f172a' }}
          />
          <Legend formatter={(label) => <span className="text-sm text-slate-700">{label}</span>} />
          <Bar dataKey="quantity" name="Sağlam" stackId="a" fill="#2563eb" maxBarSize={24} isAnimationActive={false} />
          <Bar dataKey="scrapQuantity" name="Fire" stackId="a" fill="#ea580c" maxBarSize={24} isAnimationActive={false} />
        </BarChart>
      </ResponsiveContainer>
      {data.scrapReasons.length > 0 && (
        <div className="mt-5">
          <h3 className="mb-2 text-sm font-semibold">Fire nedenleri</h3>
          <ul className="space-y-2 text-sm">
            {data.scrapReasons.map(({ reason, quantity }) => (
              <li key={reason} className="grid grid-cols-[8rem_1fr_auto] items-center gap-3">
                {scrapReasonLabels[reason]}
                <span className="h-2 rounded-full bg-slate-100">
                  <span className="block h-full rounded-full bg-orange-600" style={{ width: `${(quantity / data.scrapReasons[0].quantity) * 100}%` }} />
                </span>
                <span className="tabular-nums">{formatNumber(quantity)} ({formatRate(quantity, data.scrapQuantity)})</span>
              </li>
            ))}
          </ul>
        </div>
      )}
      <details className="mt-4 text-sm">
        <summary className="cursor-pointer text-slate-600">Tablo olarak göster</summary>
        <Table headers={['Gün', 'Sağlam', 'Fire', 'Fire oranı']}>
          {data.days.map((day) => (
            <tr key={day.date}>
              <td>{formatDay(day.date)}</td>
              <td className="tabular-nums">{formatNumber(day.quantity)}</td>
              <td className="tabular-nums">{formatNumber(day.scrapQuantity)}</td>
              <td className="tabular-nums">{formatRate(day.scrapQuantity, day.quantity + day.scrapQuantity)}</td>
            </tr>
          ))}
        </Table>
      </details>
    </>
  )
}

function ActiveOrders() {
  // En acil işler üstte.
  const params = { status: 'InProgress', pageSize: 10, sort: 'priority', desc: false }
  const orders = useQuery({
    queryKey: ['work-orders', params],
    queryFn: () => api.get<Paged<WorkOrder>>('/work-orders', params),
    refetchInterval,
  })
  return (
    <section className="mt-8">
      <h2 className="mb-3 text-lg font-semibold">Devam eden işlerin ilerlemesi</h2>
      <QueryView query={orders}>
        {(data) => (
          <Card>
            <WorkOrderTable orders={data.items} empty="Devam eden iş emri yok." />
            {data.totalCount > data.items.length && (
              <Link to="/work-orders?status=InProgress" className="block border-t border-slate-200 px-4 py-3 text-sm text-blue-700 underline underline-offset-2">
                Tümünü gör ({formatNumber(data.totalCount)})
              </Link>
            )}
          </Card>
        )}
      </QueryView>
    </section>
  )
}
