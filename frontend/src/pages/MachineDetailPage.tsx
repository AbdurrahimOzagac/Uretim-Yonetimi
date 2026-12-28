import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { api } from '../api/client.ts'
import type { Machine, MachineStatusChange, MachineStatusSummary, Paged, WorkOrder } from '../api/types.ts'
import { MachineModal, MachineStatusModal } from '../components/MachineModals.tsx'
import { Button, Card, ColumnRange, ColumnSelect, DateWarning, Facts, PageHeader, Pagination, QueryView, StatusBadge, Table } from '../components/ui.tsx'
import WorkOrderTable from '../components/WorkOrderTable.tsx'
import { formatDate, formatDuration, machineStatusLabels, stopCategoryLabels, workOrderStatusLabels } from '../lib/format.ts'
import { usePermissions } from '../lib/session.ts'
import { useLocalSort } from '../lib/sorting.ts'

export default function MachineDetailPage() {
  const { id = '' } = useParams()
  const machine = useQuery({
    queryKey: ['machines', id],
    queryFn: () => api.get<Machine>(`/machines/${encodeURIComponent(id)}`),
  })
  return (
    <>
      <Link to="/machines" className="mb-4 inline-block text-sm text-blue-700 underline underline-offset-2">
        ← Makineler
      </Link>
      <QueryView query={machine}>{(data) => <Detail key={data.id} machine={data} />}</QueryView>
    </>
  )
}

function Detail({ machine }: { machine: Machine }) {
  const can = usePermissions()
  const [modal, setModal] = useState<'edit' | 'status' | null>(null)
  const summary = useQuery({
    queryKey: ['machines', String(machine.id), 'summary'],
    queryFn: () => api.get<MachineStatusSummary>(`/machines/${machine.id}/status-summary`),
  })

  return (
    <>
      <PageHeader title={`${machine.code} · ${machine.name}`}>
        <div className="flex flex-wrap items-center gap-3">
          <StatusBadge status={machine.status} />
          {can('StopMachines') && <Button onClick={() => setModal('status')}>Durumu değiştir</Button>}
          {can('ManageMachines') && <Button variant="secondary" onClick={() => setModal('edit')}>Düzenle</Button>}
        </div>
      </PageHeader>

      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="p-5 lg:col-span-2">
          <Facts
            items={{
              Tip: machine.typeId && <Link to={`/machine-types/${machine.typeId}`} className="text-blue-700 underline underline-offset-2">{machine.type}</Link>,
              Konum: machine.location,
              'Marka / model': machine.model,
              'Seri no': machine.serialNumber,
              'Sonraki bakım': <DateWarning date={machine.nextMaintenanceDate} warning={machine.maintenanceDue && 'Bakım zamanı'} />,
              'IoT cihazı': machine.deviceId && !can('Monitor') ? machine.deviceId : machine.deviceId && (
                <Link to={`/live/${machine.id}`} className="text-blue-700 underline underline-offset-2">{machine.deviceId} · canlı izle</Link>
              ),
              'Üzerindeki iş': machine.runningWorkOrderId && (
                <Link to={`/work-orders/${machine.runningWorkOrderId}`} className="text-blue-700 underline underline-offset-2">
                  #{machine.runningWorkOrderId}
                </Link>
              ),
            }}
          />
        </Card>
        <Card className="p-5">
          <h2 className="mb-4 font-semibold">Son 30 gün</h2>
          <QueryView query={summary}>
            {(data) => (
              <Facts
                items={{
                  Aktif: formatDuration(data.activeSeconds),
                  Bakımda: formatDuration(data.maintenanceSeconds),
                  Pasif: formatDuration(data.passiveSeconds),
                }}
              />
            )}
          </QueryView>
        </Card>
      </div>

      <Orders machineId={machine.id} />
      <StatusHistory machineId={machine.id} />

      {modal === 'edit' && <MachineModal machine={machine} onClose={() => setModal(null)} />}
      {modal === 'status' && <MachineStatusModal machine={machine} onClose={() => setModal(null)} />}
    </>
  )
}

function Orders({ machineId }: { machineId: number }) {
  const [page, setPage] = useState(1)
  const [status, setStatus] = useState('')
  const { sorting, toggleSort } = useLocalSort({ sort: 'id', desc: true })
  const params = { machineId, status, page, pageSize: 10, ...sorting }
  const orders = useQuery({
    queryKey: ['work-orders', params],
    queryFn: () => api.get<Paged<WorkOrder>>('/work-orders', params),
    placeholderData: keepPreviousData,
  })
  return (
    <section className="mt-8">
      <h2 className="mb-3 text-lg font-semibold">Bu makinenin iş emirleri</h2>
      <QueryView query={orders}>
        {(data) => (
          <Card>
            <WorkOrderTable orders={data.items} sorting={sorting} onSort={(column) => { toggleSort(column); setPage(1) }}
              filters={{ status: <ColumnSelect label="Durum filtresi" options={workOrderStatusLabels} value={status} onChange={(value) => { setStatus(value); setPage(1) }} /> }}
              empty={status ? 'Bu durumda iş emri yok.' : 'Bu makineye iş emri açılmadı.'} />
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
    </section>
  )
}

function StatusHistory({ machineId }: { machineId: number }) {
  const [page, setPage] = useState(1)
  const [filters, setFilters] = useState<Record<string, string>>({})
  const { sorting, toggleSort } = useLocalSort({ sort: 'startedAt', desc: true }, true)
  const set = (name: string, value: string) => {
    setFilters({ ...filters, [name]: value })
    setPage(1)
  }
  const params = { ...filters, ...sorting, page, pageSize: 10 }
  const history = useQuery({
    queryKey: ['machines', String(machineId), 'history', params],
    queryFn: () => api.get<Paged<MachineStatusChange>>(`/machines/${machineId}/status-changes`, params),
    placeholderData: keepPreviousData,
  })
  return (
    <section className="mt-8">
      <h2 className="mb-3 text-lg font-semibold">Durum geçmişi</h2>
      <QueryView query={history}>
        {(data) => (
          <Card>
            <Table
              headers={[
                { label: 'Durum', filter: <ColumnSelect label="Geçmişte durum filtresi" options={machineStatusLabels} value={filters.status ?? ''} onChange={(value) => set('status', value)} /> },
                { label: 'Neden', filter: <ColumnSelect label="Neden filtresi" options={stopCategoryLabels} value={filters.category ?? ''} onChange={(value) => set('category', value)} /> },
                { label: 'Başlangıç', sort: 'startedAt', filter: <ColumnRange label="Başlangıç" kind="date" name="" get={(name) => filters[name] ?? ''} setFilter={set} /> },
                'Bitiş',
                { label: 'Süre', sort: 'duration' },
              ]}
              sorting={sorting}
              onSort={(column) => { toggleSort(column); setPage(1) }}
              empty={data.items.length === 0 && 'Bu filtrelere uyan dönem yok.'}
            >
              {data.items.map((change) => (
                <tr key={change.id}>
                  <td><StatusBadge status={change.status} /></td>
                  <td>
                    {change.category ? stopCategoryLabels[change.category] : '—'}
                    {change.reason && <div className="text-slate-500">{change.reason}</div>}
                  </td>
                  <td className="whitespace-nowrap">{formatDate(change.startedAt)}</td>
                  <td className="whitespace-nowrap">{change.endedAt ? formatDate(change.endedAt) : 'Sürüyor'}</td>
                  <td className="whitespace-nowrap">
                    {formatDuration(
                      ((change.endedAt ? Date.parse(change.endedAt) : history.dataUpdatedAt) - Date.parse(change.startedAt)) / 1000,
                    )}
                  </td>
                </tr>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
    </section>
  )
}
