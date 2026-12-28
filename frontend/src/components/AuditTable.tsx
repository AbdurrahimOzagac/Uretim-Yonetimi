import type { ReactNode } from 'react'
import type { AuditEntry } from '../api/types.ts'
import {
  auditActionLabels, auditSubjectLabels, formatDate, formatDay, formatNumber, machineStatusLabels, priorityLabels,
  productUnitLabels, roleLabels, stopCategoryLabels,
} from '../lib/format.ts'
import { Link } from 'react-router'
import { Table } from './ui.tsx'

const fieldLabels: Record<string, string> = {
  priority: 'Öncelik', dueDate: 'Termin', note: 'Not', product: 'Ürün', target: 'Hedef', produced: 'Üretilen', reason: 'Açıklama',
  machine: 'Makine', assignedTo: 'Operatör', operator: 'Girişi yapan', quantity: 'Sağlam', scrap: 'Fire', status: 'Durum', category: 'Neden',
  pausedOrder: 'Duraklatılan iş', code: 'Kod', stockCode: 'Stok kodu', name: 'Ad', type: 'Tip', location: 'Konum', model: 'Marka / model',
  serialNumber: 'Seri no', nextMaintenanceDate: 'Sonraki bakım', deviceId: 'IoT cihazı', unit: 'Birim', description: 'Açıklama', isActive: 'Kullanımda',
  unitProductionSeconds: 'Birim süre (sn)', fullName: 'Ad soyad', roles: 'Roller',
}

/** Tiplerin kodda sabit olduğu dönemin kayıtları; yeni kayıtlarda tipin adı yazar. */
const oldMachineTypes: Record<string, string> = {
  Press: 'Pres', Cnc: 'CNC', Lathe: 'Torna', Milling: 'Freze', Welding: 'Kaynak', Assembly: 'Montaj', Other: 'Diğer',
}

/** Sunucu değerleri kodlarıyla saklar ("Urgent"); alanına göre Türkçesi gösterilir. */
function showValue(field: string, value: unknown): string {
  if (value === null || value === undefined || value === '') return 'boş'
  if (typeof value === 'boolean') return value ? 'evet' : 'hayır'
  if (typeof value === 'number') return field === 'pausedOrder' ? `#${value}` : formatNumber(value)
  const text = String(value)
  if (field === 'dueDate' || field === 'nextMaintenanceDate') return formatDay(text)
  if (field === 'roles') return text.split(', ').map((role) => roleLabels[role as keyof typeof roleLabels] ?? role).join(', ')
  const labels: Record<string, Record<string, string>> = {
    priority: priorityLabels, status: machineStatusLabels, category: stopCategoryLabels, type: oldMachineTypes, unit: productUnitLabels,
  }
  return labels[field]?.[text] ?? text
}

type Props = {
  entries: AuditEntry[]
  showUser?: boolean
  filters?: { at: ReactNode; user: ReactNode; action: ReactNode; subject: ReactNode }
}

export default function AuditTable({ entries, showUser, filters }: Props) {
  return (
    <Table
      headers={[
        { label: 'Zaman', filter: filters?.at },
        ...(showUser ? [{ label: 'Kişi', filter: filters?.user }] : []),
        { label: 'İşlem', filter: filters?.action },
        { label: 'Kayıt', filter: filters?.subject },
        'Değişiklik',
      ]}
      empty={entries.length === 0 && 'Kayıt yok.'}
    >
      {entries.map((entry) => (
        <tr key={entry.id} className="align-top">
          <td className="whitespace-nowrap text-slate-600">{formatDate(entry.at)}</td>
          {showUser && <td className="font-medium whitespace-nowrap">{entry.userName}</td>}
          <td className="whitespace-nowrap">{auditActionLabels[entry.action]}</td>
          <td className="whitespace-nowrap">
            <span className="text-slate-500">{auditSubjectLabels[entry.subject]} </span>
            {entry.subject === 'WorkOrder' || entry.subject === 'Machine' ? (
              <Link
                to={`/${entry.subject === 'WorkOrder' ? 'work-orders' : 'machines'}/${entry.subjectId}`}
                className="text-blue-700 underline underline-offset-2"
              >
                {entry.subjectLabel}
              </Link>
            ) : entry.subjectLabel}
          </td>
          <td className="min-w-60">
            {Object.entries(entry.changes ?? {}).map(([field, change]) => (
              <div key={field} className="break-words">
                <span className="text-slate-500">{entry.subject === 'Product' && field === 'category' ? 'Kategori' : (fieldLabels[field] ?? field)}: </span>
                {change.old !== null && <span className="text-slate-500 line-through">{showValue(field, change.old)}</span>}
                {change.old !== null && ' → '}
                {showValue(field, change.new)}
              </div>
            ))}
            {!entry.changes && '—'}
          </td>
        </tr>
      ))}
    </Table>
  )
}
