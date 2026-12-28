import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Machine, Paged, Product, WorkOrder, WorkOrderStatus } from '../api/types.ts'
import SearchSelect, { type Option } from '../components/SearchSelect.tsx'
import {
  Button, Card, ErrorMessage, FormActions, Modal, PageHeader, Pagination, Progress, QueryView, SearchInput, StatusBadge, Table, TextField,
} from '../components/ui.tsx'
import { formatDate, machineStatusLabels, workOrderStatusLabels } from '../lib/format.ts'
import { quantityField, showServerError } from '../lib/forms.ts'
import { useListParams } from '../lib/useListParams.ts'

const headers = [
  { label: 'No', sort: 'id' },
  { label: 'Makine', sort: 'machine' },
  { label: 'Ürün', sort: 'product' },
  { label: 'Durum', sort: 'status' },
  { label: 'İlerleme', sort: 'progress' },
  { label: 'Oluşturulma', sort: 'createdAt' },
]
const sorts = ['id', 'machine', 'product', 'status', 'progress', 'createdAt']
const defaultSort = { sort: 'id', desc: true }

export default function WorkOrdersPage() {
  const { page, get, setPage, setFilter, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const [creating, setCreating] = useState(false)
  const search = get('search')
  const status = get('status') in workOrderStatusLabels ? get('status') : ''
  const orders = useQuery({
    queryKey: ['work-orders', { page, search, status, ...sorting }],
    queryFn: () => api.get<Paged<WorkOrder>>('/work-orders', { page, search, status, ...sorting }),
    placeholderData: keepPreviousData,
  })

  return (
    <>
      <PageHeader title="İş Emirleri">
        <Button onClick={() => setCreating(true)}>İş emri oluştur</Button>
      </PageHeader>
      <div className="mb-4 flex flex-wrap gap-3">
        <SearchInput label="Numara, makine veya ürün ara" value={search} onChange={(value) => setFilter('search', value)} />
        <select
          aria-label="Durum filtresi"
          className="rounded-md border border-slate-300 bg-white px-2 py-2 text-sm"
          value={status}
          onChange={(e) => setFilter('status', e.target.value)}
        >
          <option value="">Tüm durumlar</option>
          {(Object.entries(workOrderStatusLabels) as [WorkOrderStatus, string][]).map(([value, label]) => (
            <option key={value} value={value}>{label}</option>
          ))}
        </select>
      </div>

      <QueryView query={orders}>
        {(data) => (
          <Card>
            <Table
              headers={headers}
              sorting={sorting}
              onSort={toggleSort}
              empty={data.items.length === 0 && (search || status ? 'Bu filtrelere uyan iş emri yok.' : 'Henüz iş emri yok.')}
            >
              {data.items.map((order) => (
                <tr key={order.id}>
                  <td>
                    <Link to={`/work-orders/${order.id}`} className="font-medium text-blue-700 underline underline-offset-2">
                      #{order.id}
                    </Link>
                  </td>
                  <td>{order.machineCode}<div className="text-slate-500">{order.machineName}</div></td>
                  <td>{order.productStockCode}<div className="text-slate-500">{order.productName}</div></td>
                  <td><StatusBadge status={order.status} /></td>
                  <td><Progress produced={order.producedQuantity} target={order.targetQuantity} /></td>
                  <td className="whitespace-nowrap text-slate-600">{formatDate(order.createdAt)}</td>
                </tr>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>

      {creating && <CreateWorkOrderModal onClose={() => setCreating(false)} />}
    </>
  )
}

async function searchMachines(search: string): Promise<Option[]> {
  const { items } = await api.get<Paged<Machine>>('/machines', { search })
  return items.map((m) => ({
    id: m.id,
    label: `${m.code} · ${m.name}`,
    note: m.status === 'Active' ? undefined : machineStatusLabels[m.status],
  }))
}

async function searchProducts(search: string): Promise<Option[]> {
  const { items } = await api.get<Paged<Product>>('/products', { search })
  return items.map((p) => ({ id: p.id, label: `${p.stockCode} · ${p.name}` }))
}

const option = (message: string) =>
  z.custom<Option | undefined>((value) => value !== undefined, message).transform((value) => value!.id)

const schema = z.object({
  machineId: option('Makine seçilmelidir.'),
  productId: option('Ürün seçilmelidir.'),
  targetQuantity: quantityField,
})

function CreateWorkOrderModal({ onClose }: { onClose: () => void }) {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const { register, control, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: { machineId: undefined, productId: undefined, targetQuantity: '' },
  })
  const { errors } = formState

  const submit = handleSubmit(async (values) => {
    try {
      const order = await api.post<WorkOrder>('/work-orders', values)
      void queryClient.invalidateQueries()
      navigate(`/work-orders/${order.id}`)
    } catch (error) {
      showServerError(error, ['machineId', 'productId', 'targetQuantity'], setError)
    }
  })

  return (
    <Modal title="İş emri oluştur" onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <Controller
          control={control}
          name="machineId"
          render={({ field }) => (
            <SearchSelect label="Makine" placeholder="Kod veya ad yazın" source="machines" search={searchMachines}
              value={field.value} onChange={field.onChange} error={errors.machineId?.message} />
          )}
        />
        <Controller
          control={control}
          name="productId"
          render={({ field }) => (
            <SearchSelect label="Ürün" placeholder="Stok kodu veya ad yazın" source="products" search={searchProducts}
              value={field.value} onChange={field.onChange} error={errors.productId?.message} />
          )}
        />
        <TextField label="Hedef miktar (adet)" inputMode="numeric" placeholder="1000"
          error={errors.targetQuantity?.message} {...register('targetQuantity')} />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel="Oluştur" onClose={onClose} />
      </form>
    </Modal>
  )
}
