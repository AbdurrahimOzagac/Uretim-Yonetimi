import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Machine, MachineStatus, Paged } from '../api/types.ts'
import {
  Button, Card, ErrorMessage, FormActions, Modal, PageHeader, Pagination, QueryView, SearchInput, StatusBadge, Table, TextField,
} from '../components/ui.tsx'
import { formatDate, machineStatusLabels } from '../lib/format.ts'
import { codeField, nameField, showServerError } from '../lib/forms.ts'
import { useListParams } from '../lib/useListParams.ts'

const statuses = Object.entries(machineStatusLabels) as [MachineStatus, string][]
const selectClass = 'rounded-md border border-slate-300 bg-white px-2 py-2 text-sm'

const headers = [
  { label: 'Kod', sort: 'code' },
  { label: 'Ad', sort: 'name' },
  { label: 'Durum', sort: 'status' },
  'Durumu değiştir',
  { label: 'Eklenme', sort: 'createdAt' },
]
const sorts = ['code', 'name', 'status', 'createdAt']
const defaultSort = { sort: 'code', desc: false }

export default function MachinesPage() {
  const { page, get, setPage, setFilter, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const [adding, setAdding] = useState(false)
  const queryClient = useQueryClient()

  const search = get('search')
  const status = get('status') in machineStatusLabels ? get('status') : ''
  const machines = useQuery({
    queryKey: ['machines', { page, search, status, ...sorting }],
    queryFn: () => api.get<Paged<Machine>>('/machines', { page, search, status, ...sorting }),
    placeholderData: keepPreviousData,
  })

  const changeStatus = useMutation({
    mutationFn: ({ machine, next }: { machine: Machine; next: MachineStatus }) =>
      api.put(`/machines/${machine.id}/status`, { status: next }),
    onSettled: () => queryClient.invalidateQueries(),
  })

  return (
    <>
      <PageHeader title="Makineler">
        <Button onClick={() => setAdding(true)}>Makine ekle</Button>
      </PageHeader>

      <div className="mb-4 flex flex-wrap gap-3">
        <SearchInput label="Kod veya ad ara" value={search} onChange={(value) => setFilter('search', value)} />
        <select aria-label="Durum filtresi" className={selectClass} value={status} onChange={(e) => setFilter('status', e.target.value)}>
          <option value="">Tüm durumlar</option>
          {statuses.map(([value, label]) => (
            <option key={value} value={value}>{label}</option>
          ))}
        </select>
      </div>

      {changeStatus.error && (
        <div className="mb-4">
          <ErrorMessage message={`${changeStatus.variables.machine.code}: ${changeStatus.error.message}`} />
        </div>
      )}

      <QueryView query={machines}>
        {(data) => (
          <Card>
            <Table
              headers={headers}
              sorting={sorting}
              onSort={toggleSort}
              empty={data.items.length === 0 && (search || status ? 'Bu filtrelere uyan makine yok.' : 'Henüz makine yok.')}
            >
              {data.items.map((machine) => (
                <tr key={machine.id}>
                  <td className="font-medium">{machine.code}</td>
                  <td>{machine.name}</td>
                  <td><StatusBadge status={machine.status} /></td>
                  <td>
                    <select
                      aria-label={`${machine.code} durumu`}
                      className={selectClass}
                      value={machine.status}
                      disabled={changeStatus.isPending}
                      onChange={(e) => changeStatus.mutate({ machine, next: e.target.value as MachineStatus })}
                    >
                      {statuses.map(([value, label]) => (
                        <option key={value} value={value}>{label}</option>
                      ))}
                    </select>
                  </td>
                  <td className="whitespace-nowrap text-slate-600">{formatDate(machine.createdAt)}</td>
                </tr>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>

      {adding && <AddMachineModal onClose={() => setAdding(false)} />}
    </>
  )
}

const schema = z.object({ code: codeField, name: nameField })

function AddMachineModal({ onClose }: { onClose: () => void }) {
  const queryClient = useQueryClient()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: { code: '', name: '' },
  })

  const submit = handleSubmit(async (values) => {
    try {
      await api.post('/machines', values)
      void queryClient.invalidateQueries()
      onClose()
    } catch (error) {
      showServerError(error, ['code', 'name'], setError)
    }
  })

  return (
    <Modal title="Makine ekle" onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <TextField label="Kod" placeholder="PRES-01" error={formState.errors.code?.message} {...register('code')} />
        <TextField label="Ad" placeholder="Hidrolik pres" error={formState.errors.name?.message} {...register('name')} />
        {formState.errors.root && <ErrorMessage message={formState.errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel="Ekle" onClose={onClose} />
      </form>
    </Modal>
  )
}
