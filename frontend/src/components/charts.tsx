import type { ReactNode } from 'react'
import { Bar, BarChart, CartesianGrid, Legend, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import type { Metrics, Report } from '../api/types.ts'
import { formatDate, formatDay, formatDecimal, formatHours, formatNumber, formatPercent, formatRate, formatShortDay, formatTime, scrapReasonLabels, stopCategoryLabels } from '../lib/format.ts'
import { Card, Table } from './ui.tsx'

// Seri renkleri renk körlüğüne göre doğrulandı; anlamları bütün ekranlarda aynıdır.
const good = '#2563eb'
const scrap = '#ea580c'
const axis = { stroke: '#64748b', tickLine: false, axisLine: false, fontSize: 12 }
const tooltip = {
  contentStyle: { borderRadius: 10, border: '1px solid #e2e8f0', boxShadow: '0 4px 16px rgb(15 23 42 / 0.08)', fontSize: 13 },
  itemStyle: { color: '#0f172a' },
  labelFormatter: (date: unknown) => formatDay(String(date)),
}
const compactFormat = new Intl.NumberFormat('tr-TR', { notation: 'compact', maximumFractionDigits: 1 })

/** Önceki döneme göre fark. Renk iyileşmeyi gösterir; ok ve yazı da aynı bilgiyi taşır. */
function Delta({ value, unit, better }: { value: number | null; unit: string; better: 'up' | 'down' }) {
  if (value === null || !Number.isFinite(value)) return null
  const rounded = Math.round(value * 10) / 10
  if (rounded === 0) return <span className="text-slate-500">önceki dönemle aynı</span>
  const improved = rounded > 0 === (better === 'up')
  return (
    <span className="text-slate-500">
      <strong className={`font-semibold ${improved ? 'text-emerald-700' : 'text-red-700'}`}>
        {rounded > 0 ? '▲' : '▼'} {formatNumber(Math.abs(rounded))}{unit}
      </strong>{' '}
      önceki döneme göre
    </span>
  )
}

export function Kpi({ label, value, note }: { label: string; value: string; note?: ReactNode }) {
  return (
    <Card className="flex flex-col justify-between p-5">
      <div className="text-sm text-slate-600">{label}</div>
      <div className="mt-2 text-3xl font-semibold tracking-tight">{value}</div>
      <div className="mt-1 min-h-4 text-xs text-slate-500">{note}</div>
    </Card>
  )
}

const scrapRate = (m: Metrics) => (m.quantity + m.scrapQuantity > 0 ? m.scrapQuantity / (m.quantity + m.scrapQuantity) : null)
const points = (now: number | null, before: number | null) => (now === null || before === null ? null : (now - before) * 100)
const change = (now: number, before: number) => (before > 0 ? ((now - before) / before) * 100 : null)

export function ProductionKpis({ total, previous }: Pick<Report, 'total' | 'previous'>) {
  return (
    <>
      <Kpi label="Sağlam üretim (adet)" value={formatNumber(total.quantity)} note={<Delta value={change(total.quantity, previous.quantity)} unit="%" better="up" />} />
      <Kpi label="Fire oranı" value={formatPercent(scrapRate(total))} note={<Delta value={points(scrapRate(total), scrapRate(previous))} unit=" puan" better="down" />} />
      <Kpi label="Plansız duruş" value={formatHours(total.stopSeconds)} note={<Delta value={change(total.stopSeconds, previous.stopSeconds)} unit="%" better="down" />} />
    </>
  )
}

/** OEE kadranı ve onu oluşturan üç oran. */
export function OeeCard({ total, previous, period }: { total: Metrics; previous: Metrics; period: string }) {
  const parts: [string, number | null, string][] = [
    ['Kullanılabilirlik', total.availability, 'çalışma ÷ (çalışma + duruş)'],
    ['Performans', total.performance, 'standart süre ÷ çalışma'],
    ['Kalite', total.quality, 'sağlam ÷ toplam üretim'],
  ]
  const difference = points(total.oee, previous.oee)
  return (
    <section className="relative overflow-hidden rounded-xl bg-slate-900 p-6 text-white shadow-sm">
      <div aria-hidden="true" className="absolute -top-32 -right-24 size-80 rounded-full bg-blue-600/30 blur-3xl" />
      <div className="relative flex items-baseline justify-between gap-3">
        <h2 className="font-semibold">Genel ekipman etkinliği (OEE)</h2>
        <span className="text-xs text-slate-400">{period}</span>
      </div>
      <div className="relative mt-4 grid items-center gap-6 sm:grid-cols-[13rem_1fr]">
        <Gauge value={total.oee} difference={difference} />
        <dl className="space-y-4">
          {parts.map(([label, value, formula]) => (
            <div key={label}>
              <div className="flex items-baseline justify-between gap-3 text-sm">
                <dt>{label} <span className="ml-1 text-xs text-slate-400">{formula}</span></dt>
                <dd className="font-semibold tabular-nums">{formatPercent(value)}</dd>
              </div>
              <div className="mt-1.5 h-1.5 rounded-full bg-white/10">
                <div className="h-full rounded-full bg-blue-400" style={{ width: `${Math.min(value ?? 0, 1) * 100}%` }} />
              </div>
            </div>
          ))}
        </dl>
      </div>
      <p className="relative mt-5 text-xs text-slate-400">
        OEE bu üç oranın çarpımıdır. Yalnızca vardiya saatleri sayılır; planlı bakım ve işi olmayan süre OEE’yi düşürmez.
      </p>
    </section>
  )
}

function Gauge({ value, difference }: { value: number | null; difference: number | null }) {
  // Alt kısmı açık 270 derecelik yay; çevresi 100 birim sayılır.
  const arc = { cx: 60, cy: 60, r: 50, pathLength: 100, fill: 'none', strokeWidth: 9, strokeLinecap: 'round' as const, transform: 'rotate(135 60 60)' }
  return (
    <div className="relative mx-auto w-full max-w-52">
      <svg viewBox="0 0 120 108" role="img" aria-label={`OEE ${formatPercent(value)}`}>
        <circle {...arc} stroke="rgb(255 255 255 / 0.12)" strokeDasharray="75 100" />
        {value !== null && value > 0 && <circle {...arc} stroke="#60a5fa" strokeDasharray={`${value * 75} 100`} />}
      </svg>
      <div className="absolute inset-0 flex flex-col items-center justify-center">
        <span className="text-4xl font-semibold tracking-tight">{formatPercent(value)}</span>
        {difference !== null && Math.abs(difference) >= 0.05 && (
          <span className="mt-1 text-xs text-slate-300">{difference > 0 ? '▲' : '▼'} {formatNumber(Math.round(Math.abs(difference) * 10) / 10)} puan</span>
        )}
      </div>
    </div>
  )
}

function ChartCard({ title, text, children }: { title: string; text?: string; children: ReactNode }) {
  return (
    <Card className="min-w-0 p-5">
      <h2 className="font-semibold">{title}</h2>
      {text && <p className="text-sm text-slate-500">{text}</p>}
      <div className="mt-4">{children}</div>
    </Card>
  )
}

const Empty = () => <p className="py-10 text-center text-sm text-slate-500">Bu tarihlerde kayıt yok.</p>

export function ProductionChart({ days }: Pick<Report, 'days'>) {
  const rows = days.map(({ date, metrics }) => ({ date, quantity: metrics.quantity, scrap: metrics.scrapQuantity }))
  return (
    <ChartCard title="Günlük üretim ve fire" text="Adet">
      {rows.every((row) => row.quantity + row.scrap === 0) ? <Empty /> : (
        <>
          <ResponsiveContainer width="100%" height={260}>
            <BarChart data={rows} accessibilityLayer>
              <CartesianGrid vertical={false} stroke="#e2e8f0" />
              <XAxis dataKey="date" tickFormatter={formatShortDay} minTickGap={24} {...axis} />
              <YAxis allowDecimals={false} tickFormatter={(value) => compactFormat.format(value)} width={56} {...axis} />
              <Tooltip cursor={{ fill: '#f1f5f9' }} formatter={(value) => formatNumber(Number(value))} {...tooltip} />
              <Legend formatter={(label) => <span className="text-sm text-slate-700">{label}</span>} />
              <Bar dataKey="quantity" name="Sağlam" stackId="a" fill={good} maxBarSize={24} isAnimationActive={false} />
              <Bar dataKey="scrap" name="Fire" stackId="a" fill={scrap} maxBarSize={24} isAnimationActive={false} />
            </BarChart>
          </ResponsiveContainer>
          <DataTable headers={['Gün', 'Sağlam', 'Fire', 'Fire oranı']}
            rows={rows.map((row) => [formatDay(row.date), formatNumber(row.quantity), formatNumber(row.scrap), formatRate(row.scrap, row.quantity + row.scrap)])} />
        </>
      )}
    </ChartCard>
  )
}

export function OeeChart({ days }: Pick<Report, 'days'>) {
  // Çalışılmayan günün oranı yoktur; çizgi o günü atlar.
  const rows = days.filter((day) => day.metrics.oee !== null).map(({ date, metrics }) => ({ date, oee: metrics.oee! * 100 }))
  return (
    <ChartCard title="OEE eğilimi" text="Yüzde; çalışılmayan günler gösterilmez">
      {rows.length === 0 ? <Empty /> : (
        <>
          <ResponsiveContainer width="100%" height={260}>
            <LineChart data={rows} margin={{ right: 12 }} accessibilityLayer>
              <CartesianGrid vertical={false} stroke="#e2e8f0" />
              <XAxis dataKey="date" tickFormatter={formatShortDay} minTickGap={24} {...axis} />
              <YAxis domain={[0, 100]} ticks={[0, 25, 50, 75, 100]} tickFormatter={(value) => `%${value}`} width={48} {...axis} />
              <Tooltip formatter={(value) => [formatPercent(Number(value) / 100), 'OEE']} {...tooltip} />
              <Line dataKey="oee" name="OEE" stroke={good} strokeWidth={2} dot={rows.length < 2} activeDot={{ r: 5, stroke: '#fff', strokeWidth: 2 }} isAnimationActive={false} />
            </LineChart>
          </ResponsiveContainer>
          <DataTable headers={['Gün', 'OEE']} rows={rows.map((row) => [formatDay(row.date), formatPercent(row.oee / 100)])} />
        </>
      )}
    </ChartCard>
  )
}

/** Büyükten küçüğe yatay çubuklar; değer her satırda yazar. */
function BarList({ rows, color }: { rows: { label: string; value: number; text: string }[]; color: string }) {
  if (rows.length === 0) return <Empty />
  return (
    <ul className="space-y-3 text-sm">
      {rows.map((row) => (
        <li key={row.label}>
          <div className="flex justify-between gap-3">
            <span>{row.label}</span>
            <span className="text-slate-600 tabular-nums">{row.text}</span>
          </div>
          <div className="mt-1.5 h-2 rounded-full bg-slate-100">
            <div className="h-full rounded-full" style={{ width: `${(row.value / rows[0].value) * 100}%`, background: color }} />
          </div>
        </li>
      ))}
    </ul>
  )
}

export function ScrapReasons({ rows }: { rows: Report['scrapReasons'] }) {
  const total = rows.reduce((sum, row) => sum + row.quantity, 0)
  return (
    <ChartCard title="Fire nedenleri" text="Adet ve toplam firedeki payı">
      <BarList color={scrap} rows={rows.map(({ reason, quantity }) => ({ label: scrapReasonLabels[reason], value: quantity, text: `${formatNumber(quantity)} · ${formatRate(quantity, total)}` }))} />
    </ChartCard>
  )
}

export function StopReasons({ rows }: { rows: Report['stops'] }) {
  const total = rows.reduce((sum, row) => sum + row.seconds, 0)
  return (
    <ChartCard title="Duruş nedenleri" text="Vardiya saatleri içindeki süre">
      <BarList color={good} rows={rows.map(({ category, seconds }) => ({ label: stopCategoryLabels[category], value: seconds, text: `${formatHours(seconds)} · ${formatRate(seconds, total)}` }))} />
    </ChartCard>
  )
}

export function MachineOutputChart({ machines }: { machines: Report['machines'] }) {
  const top = machines.filter((m) => m.metrics.quantity > 0).sort((a, b) => b.metrics.quantity - a.metrics.quantity).slice(0, 10)
  return (
    <ChartCard title="Makine bazlı üretim" text="En çok üreten 10 makine, sağlam adet">
      <BarList color={good} rows={top.map((m) => ({ label: `${m.code} · ${m.name}`, value: m.metrics.quantity, text: formatNumber(m.metrics.quantity) }))} />
    </ChartCard>
  )
}

type Reading = { at: string; value: number | null }

/** Cihaz ölçümünün son 24 saati. Veri gelmeyen aralıkta çizgi kopar; oraya tahmin çizilmez. */
export function ReadingChart({ title, unit, readings }: { title: string; unit: string; readings: Reading[] }) {
  const known = readings.filter((r) => r.value !== null)
  const text = (value: number) => `${formatDecimal(value)} ${unit}`
  return (
    <ChartCard title={title} text={`${unit}, beş dakikalık ortalama`}>
      {known.length === 0 ? <p className="py-10 text-center text-sm text-slate-500">Son 24 saatte ölçüm yok.</p> : (
        <>
          <ResponsiveContainer width="100%" height={220}>
            <LineChart data={readings} margin={{ right: 12 }} accessibilityLayer>
              <CartesianGrid vertical={false} stroke="#e2e8f0" />
              <XAxis dataKey="at" tickFormatter={formatTime} minTickGap={48} {...axis} />
              <YAxis domain={[0, 'auto']} width={40} {...axis} />
              <Tooltip {...tooltip} labelFormatter={(at) => formatDate(String(at))} formatter={(value) => [text(Number(value)), title]} />
              <Line dataKey="value" stroke={good} strokeWidth={2} dot={known.length < 4 && { r: 3 }} activeDot={{ r: 5, stroke: '#fff', strokeWidth: 2 }} isAnimationActive={false} />
            </LineChart>
          </ResponsiveContainer>
          <DataTable headers={['Zaman', title]} rows={known.map((r) => [formatDate(r.at), text(r.value!)])} />
        </>
      )}
    </ChartCard>
  )
}

function DataTable({ headers, rows }: { headers: string[]; rows: string[][] }) {
  return (
    <details className="mt-3 text-sm print:hidden">
      <summary className="cursor-pointer text-slate-600">Tablo olarak göster</summary>
      <div className="max-h-80 overflow-y-auto">
        <Table headers={headers}>
          {rows.map((row) => <tr key={row[0]}>{row.map((cell, index) => <td key={headers[index]} className="tabular-nums">{cell}</td>)}</tr>)}
        </Table>
      </div>
    </details>
  )
}
