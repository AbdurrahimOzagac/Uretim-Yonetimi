import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { api } from '../api/client.ts'
import type { LiveDetail } from '../api/types.ts'
import { Kpi, ReadingChart } from '../components/charts.tsx'
import { Card, Facts, PageHeader, QueryView, StatusBadge } from '../components/ui.tsx'
import { formatDate, formatDecimal, formatDuration, formatNumber } from '../lib/format.ts'
import { conflictOf, liveInterval, liveViews, secondsSince, viewOf } from '../lib/live.ts'

export default function LiveDetailPage() {
  const { id = '' } = useParams()
  const live = useQuery({
    queryKey: ['live', id],
    queryFn: () => api.get<LiveDetail>(`/live/${encodeURIComponent(id)}`),
    refetchInterval: liveInterval,
  })
  return (
    <>
      <Link to="/live" className="mb-4 inline-block text-sm text-blue-700 underline underline-offset-2">← Canlı İzleme</Link>
      <QueryView query={live}>{(data) => <Detail {...data} />}</QueryView>
    </>
  )
}

function Detail({ machine, now, counted, points }: LiveDetail) {
  const view = viewOf(machine)
  const conflict = conflictOf(machine)
  const reading = (value: number | null, unit: string) => (value === null ? '—' : `${formatDecimal(value)} ${unit}`)
  return (
    <>
      <PageHeader title={`${machine.code} · ${machine.name}`}>
        <span className={`rounded-full border px-3 py-1 text-sm font-medium ${liveViews[view].tile}`}>{liveViews[view].label}</span>
      </PageHeader>
      {view === 'offline' && (
        <p className="mb-4 rounded-md bg-slate-200/70 px-4 py-3 text-sm text-slate-700">
          {machine.receivedAt ? `Cihazdan en son ${formatDate(machine.receivedAt)} tarihinde haber alındı; aşağıdaki değerler o andan kalmadır.` : 'Bu cihazdan henüz hiç veri gelmedi.'}
        </p>
      )}
      {view === 'clock' && (
        <p className="mb-4 rounded-md bg-amber-50 px-4 py-3 text-sm text-amber-950">
          Cihazın saati yanlış olduğu için ölçümleri kaydedilmiyor. Saat düzelince sayaç, aradaki parçaları kendiliğinden tamamlar.
        </p>
      )}
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <Kpi label="Makinenin saydığı, son 24 saat" value={formatNumber(counted)} note="Parça, fire dahil" />
        <Kpi label="Sayaç" value={machine.counter === null ? '—' : formatNumber(machine.counter)} note="Cihazın bugüne kadarki toplamı" />
        <Kpi label="Sıcaklık" value={reading(machine.temperature, '°C')} />
        <Kpi label="Akım" value={reading(machine.current, 'A')} />
      </div>
      <Card className="mt-4 p-5">
        <Facts items={{
          'Cihazın ölçtüğü': machine.state && machine.stateSince && (
            <>
              {liveViews[machine.state === 'Fault' ? 'fault' : machine.state === 'Running' ? 'running' : 'idle'].label}
              {machine.faultCode && ` (${machine.faultCode})`}, {formatDuration(secondsSince(machine.stateSince, now))}
            </>
          ),
          'Kayıttaki durum': (
            <>
              <StatusBadge status={machine.status} />
              {conflict && <span className="ml-2 text-xs text-amber-900">Cihazla uyuşmuyor</span>}
            </>
          ),
          'Üzerindeki iş': machine.workOrderId && <Link to={`/work-orders/${machine.workOrderId}`} className="text-blue-700 underline underline-offset-2">#{machine.workOrderId}</Link>,
          'IoT cihazı': machine.deviceId,
          'Son ölçüm': machine.at && `${formatDuration(secondsSince(machine.at, now))} önce`,
          Makine: <Link to={`/machines/${machine.id}`} className="text-blue-700 underline underline-offset-2">Makine kaydı ve geçmişi</Link>,
        }} />
      </Card>
      <div className="mt-4 grid gap-4 xl:grid-cols-2">
        <ReadingChart title="Sıcaklık" unit="°C" readings={points.map((p) => ({ at: p.at, value: p.temperature }))} />
        <ReadingChart title="Akım" unit="A" readings={points.map((p) => ({ at: p.at, value: p.current }))} />
      </div>
    </>
  )
}
