import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client.ts'
import type { Machine, Paged } from '../api/types.ts'
import LinkRow from './LinkRow.tsx'
import { MachineStatusModal } from './MachineModals.tsx'
import {
  Button, Card, ColumnInput, ColumnRange, ColumnSelect, DateWarning, FilterCheckbox, Pagination, QueryView, SearchInput, StatusBadge, Table,
  type Header,
} from './ui.tsx'
import { filterValue } from '../lib/columnFilters.ts'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { formatDate, formatDayOf, machineStatusLabels } from '../lib/format.ts'
import { locationOptions, useLocations } from '../lib/locations.ts'
import { usePermissions } from '../lib/session.ts'
import { useListParams } from '../lib/useListParams.ts'

const sorts = ['code', 'name', 'type', 'location', 'status', 'nextMaintenanceDate', 'createdAt']
const defaultSort = { sort: 'code', desc: false }
const filterNames = [
  'search', 'maintenanceDue', 'code', 'name', 'status', 'type', 'location', 'maintenanceFrom', 'maintenanceTo', 'createdFrom', 'createdTo',
]

/** typeId verilirse yalnızca o tipin makineleri; tip sütunu ve filtresi gösterilmez. */
export default function MachineList({ typeId }: { typeId?: number }) {
  const { page, get, setPage, setFilter, clearFilters, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const [changing, setChanging] = useState<Machine | null>(null)
  const types = useDefinitions('machine-types')
  const locations = useLocations()
  const [search, code, name, location] = [get('search'), get('code'), get('name'), get('location')]
  const status = get('status') in machineStatusLabels ? get('status') : ''
  const chosenType = filterValue('id', get('type'))
  const filters = {
    search, code, name, status, location, maintenanceDue: get('maintenanceDue') === 'true' ? 'true' : '',
    maintenanceFrom: filterValue('date', get('maintenanceFrom')), maintenanceTo: filterValue('date', get('maintenanceTo')),
    createdFrom: filterValue('date', get('createdFrom')), createdTo: filterValue('date', get('createdTo')),
    ...(typeId === undefined && { typeId: chosenType }),
  }
  const filtered = Object.values(filters).some(Boolean)
  const params = { page, ...filters, ...(typeId !== undefined && { typeId }), ...sorting }
  const machines = useQuery({
    queryKey: ['machines', params],
    queryFn: () => api.get<Paged<Machine>>('/machines', params),
    placeholderData: keepPreviousData,
  })
  const can = usePermissions()
  const headers: Header[] = [
    {
      label: 'Kod', sort: 'code',
      filter: <ColumnInput label="Kod filtresi" value={code} onChange={(value) => setFilter('code', value)} />,
    },
    {
      label: 'Ad', sort: 'name',
      filter: <ColumnInput label="Ad filtresi" value={name} onChange={(value) => setFilter('name', value)} />,
    },
    {
      label: 'Durum', sort: 'status',
      filter: <ColumnSelect label="Durum filtresi" options={machineStatusLabels} value={status} onChange={(value) => setFilter('status', value)} />,
    },
    ...(typeId === undefined ? [{
      label: 'Tip', sort: 'type',
      filter: <ColumnSelect label="Tip filtresi" options={toOptions(types.data)} value={chosenType} onChange={(value) => setFilter('type', value)} />,
    }] : []),
    {
      label: 'Konum', sort: 'location',
      filter: <ColumnSelect label="Konum filtresi" options={locationOptions(locations.data)} value={location} onChange={(value) => setFilter('location', value)} />,
    },
    {
      label: 'Sonraki bakım', sort: 'nextMaintenanceDate',
      filter: <ColumnRange label="Sonraki bakım" kind="date" name="maintenance" get={get} setFilter={setFilter} />,
    },
    {
      label: 'Eklenme', sort: 'createdAt',
      filter: <ColumnRange label="Eklenme" kind="date" name="created" get={get} setFilter={setFilter} />,
    },
    'İşlem',
  ]

  return (
    <>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <SearchInput label="Kod veya ad ara" value={search} onChange={(value) => setFilter('search', value)} />
        <FilterCheckbox label="Bakımı yaklaşanlar" checked={filters.maintenanceDue !== ''} onChange={(checked) => setFilter('maintenanceDue', checked ? 'true' : '')} />
        {filtered && <Button variant="secondary" onClick={() => clearFilters(filterNames)}>Filtreleri temizle</Button>}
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
                  {typeId === undefined && (
                    <td>{machine.typeId ? <Link to={`/machine-types/${machine.typeId}`} className="text-blue-700 underline underline-offset-2">{machine.type}</Link> : '—'}</td>
                  )}
                  <td>{machine.location ?? '—'}</td>
                  <td><DateWarning date={machine.nextMaintenanceDate} warning={machine.maintenanceDue && 'Bakım zamanı'} /></td>
                  <td className="whitespace-nowrap text-slate-600" title={formatDate(machine.createdAt)}>{formatDayOf(machine.createdAt)}</td>
                </LinkRow>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>

      {changing && <MachineStatusModal machine={changing} onClose={() => setChanging(null)} />}
    </>
  )
}
