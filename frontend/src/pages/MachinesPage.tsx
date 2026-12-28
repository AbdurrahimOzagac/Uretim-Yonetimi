import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../api/client.ts'
import type { Machine, Paged } from '../api/types.ts'
import LinkRow from '../components/LinkRow.tsx'
import { MachineModal, MachineStatusModal } from '../components/MachineModals.tsx'
import {
  Button, Card, DateWarning, FilterCheckbox, FilterSelect, PageHeader, Pagination, QueryView, SearchInput, StatusBadge, Table,
} from '../components/ui.tsx'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { formatDate, machineStatusLabels } from '../lib/format.ts'
import { usePermissions } from '../lib/session.ts'
import { useListParams } from '../lib/useListParams.ts'

const headers = [
  { label: 'Kod', sort: 'code' },
  { label: 'Ad', sort: 'name' },
  { label: 'Durum', sort: 'status' },
  { label: 'Tip', sort: 'type' },
  { label: 'Konum', sort: 'location' },
  { label: 'Sonraki bakım', sort: 'nextMaintenanceDate' },
  { label: 'Eklenme', sort: 'createdAt' },
  'İşlem',
]
const sorts = ['code', 'name', 'type', 'location', 'status', 'nextMaintenanceDate', 'createdAt']
const defaultSort = { sort: 'code', desc: false }

export default function MachinesPage() {
  const { page, get, setPage, setFilter, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const [adding, setAdding] = useState(false)
  const [changing, setChanging] = useState<Machine | null>(null)

  const search = get('search')
  const status = get('status') in machineStatusLabels ? get('status') : ''
  const types = useDefinitions('machine-types')
  const typeId = /^\d{1,9}$/.test(get('type')) ? get('type') : ''
  const maintenanceDue = get('maintenanceDue') === 'true'
  const params = { page, search, status, typeId, maintenanceDue: maintenanceDue || undefined, ...sorting }
  const machines = useQuery({
    queryKey: ['machines', params],
    queryFn: () => api.get<Paged<Machine>>('/machines', params),
    placeholderData: keepPreviousData,
  })
  const can = usePermissions()
  const filtered = search || status || typeId || maintenanceDue

  return (
    <>
      <PageHeader title="Makineler">
        {can('ManageMachines') && <Button onClick={() => setAdding(true)}>Makine ekle</Button>}
      </PageHeader>

      <div className="mb-4 flex flex-wrap items-center gap-3">
        <SearchInput label="Kod veya ad ara" value={search} onChange={(value) => setFilter('search', value)} />
        <FilterSelect label="Durum filtresi" all="Tüm durumlar" options={machineStatusLabels} value={status} onChange={(value) => setFilter('status', value)} />
        <FilterSelect label="Tip filtresi" all="Tüm tipler" options={toOptions(types.data)} value={typeId} onChange={(value) => setFilter('type', value)} />
        <FilterCheckbox label="Bakımı yaklaşanlar" checked={maintenanceDue} onChange={(checked) => setFilter('maintenanceDue', checked ? 'true' : '')} />
      </div>

      <QueryView query={machines}>
        {(data) => (
          <Card>
            <Table
              headers={headers}
              sorting={sorting}
              onSort={toggleSort}
              empty={data.items.length === 0 && (filtered ? 'Bu filtrelere uyan makine yok.' : 'Henüz makine yok.')}
            >
              {data.items.map((machine) => (
                <LinkRow
                  key={machine.id}
                  to={`/machines/${machine.id}`}
                  name={machine.code}
                  action="Detay"
                  extra={can('StopMachines') && (
                    <Button variant="secondary" aria-label={`${machine.code}: Durumu değiştir`} className="whitespace-nowrap" onClick={() => setChanging(machine)}>
                      Durum
                    </Button>
                  )}
                >
                  <td className="font-medium whitespace-nowrap">{machine.code}</td>
                  <td>{machine.name}</td>
                  <td>
                    <StatusBadge status={machine.status} />
                    {machine.runningWorkOrderId && (
                      <div className="mt-1 text-xs whitespace-nowrap text-slate-600">#{machine.runningWorkOrderId} çalışıyor</div>
                    )}
                  </td>
                  <td>{machine.type ?? '—'}</td>
                  <td>{machine.location ?? '—'}</td>
                  <td><DateWarning date={machine.nextMaintenanceDate} warning={machine.maintenanceDue && 'Bakım zamanı'} /></td>
                  <td className="whitespace-nowrap text-slate-600">{formatDate(machine.createdAt)}</td>
                </LinkRow>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>

      {adding && <MachineModal machine={null} onClose={() => setAdding(false)} />}
      {changing && <MachineStatusModal machine={changing} onClose={() => setChanging(null)} />}
    </>
  )
}
