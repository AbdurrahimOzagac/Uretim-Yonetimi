import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client.ts'
import type { Dashboard, MachineBoardItem, Paged, Report, WorkOrder } from '../api/types.ts'
import { Kpi, MachineOutputChart, OeeCard, OeeChart, ProductionChart, ProductionKpis, ScrapReasons, StopReasons } from '../components/charts.tsx'
import { Icon } from '../components/icons.tsx'
import MachineBoard from '../components/MachineBoard.tsx'
import { Card, PageHeader, Progress, QueryView, Segmented } from '../components/ui.tsx'
import WorkOrderTable from '../components/WorkOrderTable.tsx'
import { dayFromToday, formatNumber, percent } from '../lib/format.ts'

const refetchInterval = 30_000
// Tam haftalar: her iki dönemde de aynı sayıda hafta sonu vardır, karşılaştırma adil olur.
const periods = { 7: 'Son 7 gün', 28: 'Son 4 hafta', 91: 'Son 13 hafta' }

export default function DashboardPage() {
  const [days, setDays] = useState(28)
  const dashboard = useQuery({ queryKey: ['dashboard'], queryFn: () => api.get<Dashboard>('/dashboard'), refetchInterval })
  const board = useQuery({ queryKey: ['dashboard', 'machines'], queryFn: () => api.get<MachineBoardItem[]>('/dashboard/machines'), refetchInterval })
  // Bugün henüz bitmediği için ayrı gösterilir; dönem dünle biter.
  const today = { from: dayFromToday(), to: dayFromToday() }
  const todayReport = useQuery({ queryKey: ['reports', today], queryFn: () => api.get<Report>('/reports', today), refetchInterval })
  const range = { from: dayFromToday(-days), to: dayFromToday(-1) }
  const report = useQuery({
    queryKey: ['reports', range],
    queryFn: () => api.get<Report>('/reports', range),
    placeholderData: keepPreviousData,
    refetchInterval: 5 * 60_000,
  })

  return (
    <>
      <PageHeader title="Dashboard">
        <Segmented label="Dönem" options={periods} value={String(days)} onChange={(value) => setDays(Number(value))} />
      </PageHeader>
      <div className="space-y-4">
        {dashboard.data && <Alerts data={dashboard.data} />}
        <QueryView query={report}>
          {({ total, previous }) => (
            <div className="grid gap-4 xl:grid-cols-[3fr_2fr]">
              <OeeCard total={total} previous={previous} period={`${periods[days as keyof typeof periods]}, bugün hariç`} />
              <div className="grid grid-cols-2 gap-4">
                <Kpi label="Bugün üretilen (adet)" value={todayReport.data ? formatNumber(todayReport.data.total.quantity) : '…'} note="Şu ana kadar" />
                <ProductionKpis total={total} previous={previous} />
              </div>
            </div>
          )}
        </QueryView>
        <QueryView query={board}>{(machines) => <MachineBoard machines={machines} />}</QueryView>
        {report.data && (
          <>
            <div className="grid gap-4 xl:grid-cols-2">
              <ProductionChart days={report.data.days} />
              <OeeChart days={report.data.days} />
            </div>
            <div className="grid gap-4 xl:grid-cols-3">
              <MachineOutputChart machines={report.data.machines} />
              <StopReasons rows={report.data.stops} />
              <ScrapReasons rows={report.data.scrapReasons} />
            </div>
          </>
        )}
        <QueryView query={dashboard}>{(data) => <Orders data={data} />}</QueryView>
      </div>
      <ActiveOrders />
    </>
  )
}

function Alerts({ data }: { data: Dashboard }) {
  const alert = 'flex items-center gap-3 rounded-xl px-4 py-3 text-sm'
  return (
    <div className="grid gap-4 empty:hidden sm:grid-cols-2">
      {data.overdueOrders > 0 && (
        <Link to="/work-orders?overdue=true&sort=dueDate&desc=false" className={`${alert} bg-red-50 text-red-900 hover:bg-red-100`}>
          <Icon name="alert" />
          <span><strong>{formatNumber(data.overdueOrders)} iş emri gecikti.</strong> Listeyi aç →</span>
        </Link>
      )}
      {data.machinesDueForMaintenance > 0 && (
        <Link to="/machines?maintenanceDue=true&sort=nextMaintenanceDate&desc=false" className={`${alert} bg-amber-50 text-amber-950 hover:bg-amber-100`}>
          <Icon name="alert" />
          <span><strong>{formatNumber(data.machinesDueForMaintenance)} makinenin bakım zamanı geldi.</strong> Listeyi aç →</span>
        </Link>
      )}
    </div>
  )
}

function Orders({ data }: { data: Dashboard }) {
  const tiles: [string, number, string][] = [
    ['Toplam iş emri', data.totalOrders, '/work-orders'],
    ['Devam eden', data.activeOrders, '/work-orders?status=InProgress'],
    ['Bekleyen', data.pendingOrders, '/work-orders?status=Pending'],
    ['Tamamlanan', data.completedOrders, '/work-orders?status=Completed'],
    ['İptal edilen', data.cancelledOrders, '/work-orders?status=Cancelled'],
  ]
  return (
    <Card className="p-5">
      <div className="grid grid-cols-2 gap-4 md:grid-cols-5">
        {tiles.map(([label, value, to]) => (
          <Link key={label} to={to} className="group rounded-md outline-offset-4">
            <div className="text-sm text-slate-600">{label}</div>
            <div className="mt-1 text-2xl font-semibold group-hover:text-blue-700">{formatNumber(value)}</div>
          </Link>
        ))}
      </div>
      <div className="mt-5 border-t border-slate-100 pt-4">
        <div className="mb-2 flex flex-wrap items-baseline justify-between gap-2 text-sm">
          <span>Hedef ve gerçekleşen üretim <span className="text-slate-500">(iptal edilenler hariç)</span></span>
          <strong>%{percent(data.producedQuantity, data.targetQuantity)}</strong>
        </div>
        <Progress produced={data.producedQuantity} target={data.targetQuantity} />
      </div>
    </Card>
  )
}

function ActiveOrders() {
  // En acil işler üstte.
  const params = { status: 'InProgress', pageSize: 5, sort: 'priority', desc: false }
  const orders = useQuery({ queryKey: ['work-orders', params], queryFn: () => api.get<Paged<WorkOrder>>('/work-orders', params), refetchInterval })
  return (
    <section className="mt-8">
      <h2 className="mb-3 text-lg font-semibold">Devam eden en acil işler</h2>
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
