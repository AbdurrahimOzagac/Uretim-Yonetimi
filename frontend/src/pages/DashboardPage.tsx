import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { Bar, BarChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { api } from '../api/client.ts'
import type { Dashboard, Paged, WorkOrder } from '../api/types.ts'
import { Card, PageHeader, Progress, QueryView, Table } from '../components/ui.tsx'
import { formatNumber, percent } from '../lib/format.ts'

const refetchInterval = 30_000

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
  const axis = { stroke: '#64748b', tickLine: false, axisLine: false, fontSize: 12 }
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

function ActiveOrders() {
  const params = { status: 'InProgress', pageSize: 10 }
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
            <Table headers={['No', 'Makine', 'Ürün', 'İlerleme']} empty={data.items.length === 0 && 'Devam eden iş emri yok.'}>
              {data.items.map((order) => (
                <tr key={order.id}>
                  <td>
                    <Link to={`/work-orders/${order.id}`} className="font-medium text-blue-700 underline underline-offset-2">#{order.id}</Link>
                  </td>
                  <td>{order.machineCode}</td>
                  <td>{order.productName}</td>
                  <td><Progress produced={order.producedQuantity} target={order.targetQuantity} /></td>
                </tr>
              ))}
            </Table>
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
