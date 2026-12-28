import { useQuery } from '@tanstack/react-query'
import { getSystemStatus, type SystemStatus } from '../api/health.ts'

const labels: Record<SystemStatus, { text: string; dot: string }> = {
  ok: { text: 'Sistem çalışıyor', dot: 'bg-emerald-500' },
  'database-down': { text: 'Veritabanına ulaşılamıyor', dot: 'bg-amber-500' },
  'api-down': { text: 'Sunucuya ulaşılamıyor', dot: 'bg-red-500' },
}

export default function SystemStatusBadge() {
  const { data } = useQuery({
    queryKey: ['system-status'],
    queryFn: getSystemStatus,
    refetchInterval: 15_000,
  })
  const label = data ? labels[data] : { text: 'Kontrol ediliyor…', dot: 'bg-slate-300' }

  return (
    <span role="status" className="flex items-center gap-2 text-sm text-slate-600">
      <span className={`size-2 rounded-full ${label.dot}`} />
      {label.text}
    </span>
  )
}
