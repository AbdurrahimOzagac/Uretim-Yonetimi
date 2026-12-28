import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { useNavigate } from 'react-router'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Paged, WorkOrder } from '../api/types.ts'
import SearchSelect, { type Option } from '../components/SearchSelect.tsx'
import {
  Button, Card, ErrorMessage, FilterCheckbox, FilterSelect, FormActions, Modal, PageHeader, Pagination, QueryView, SearchInput, SelectField,
  TextAreaField, TextField,
} from '../components/ui.tsx'
import WorkOrderTable from '../components/WorkOrderTable.tsx'
import { dayFromToday, priorityLabels, workOrderStatusLabels } from '../lib/format.ts'
import { optionalDay, optionalText, quantityField, showServerError } from '../lib/forms.ts'
import { searchMachines, searchProducts, useMachineFilters, useProductFilters } from '../lib/options.ts'
import { useCan } from '../lib/session.ts'
import { useListParams } from '../lib/useListParams.ts'

const sorts = ['id', 'machine', 'product', 'priority', 'dueDate', 'status', 'progress']
const defaultSort = { sort: 'id', desc: true }
const dateClass = 'rounded-md border border-slate-300 bg-white px-2 py-1.5'

export default function WorkOrdersPage() {
  const { page, get, setPage, setFilter, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const canPlan = useCan('Plan')
  const [creating, setCreating] = useState(false)
  const search = get('search')
  const status = get('status') in workOrderStatusLabels ? get('status') : ''
  const priority = get('priority') in priorityLabels ? get('priority') : ''
  const overdue = get('overdue') === 'true'
  const [createdFrom, createdTo] = [get('createdFrom'), get('createdTo')]
  const params = {
    page, search, status, priority, overdue: overdue || undefined, createdFrom: createdFrom || undefined, createdTo: createdTo || undefined, ...sorting,
  }
  const orders = useQuery({
    queryKey: ['work-orders', params],
    queryFn: () => api.get<Paged<WorkOrder>>('/work-orders', params),
    placeholderData: keepPreviousData,
  })

  return (
    <>
      <PageHeader title="İş Emirleri">
        {canPlan && <Button onClick={() => setCreating(true)}>İş emri oluştur</Button>}
      </PageHeader>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <SearchInput label="Numara, makine veya ürün ara" value={search} onChange={(value) => setFilter('search', value)} />
        <FilterSelect label="Durum filtresi" all="Tüm durumlar" options={workOrderStatusLabels} value={status} onChange={(value) => setFilter('status', value)} />
        <FilterSelect label="Öncelik filtresi" all="Tüm öncelikler" options={priorityLabels} value={priority} onChange={(value) => setFilter('priority', value)} />
        <FilterCheckbox label="Gecikenler" checked={overdue} onChange={(checked) => setFilter('overdue', checked ? 'true' : '')} />
        <span className="flex items-center gap-2 text-sm">
          Açılış
          <input type="date" aria-label="Açılış tarihi, en erken" className={dateClass} value={createdFrom} onChange={(e) => setFilter('createdFrom', e.target.value)} />
          –
          <input type="date" aria-label="Açılış tarihi, en geç" className={dateClass} value={createdTo} onChange={(e) => setFilter('createdTo', e.target.value)} />
        </span>
      </div>

      <QueryView query={orders}>
        {(data) => (
          <Card>
            <WorkOrderTable
              orders={data.items}
              sorting={sorting}
              onSort={toggleSort}
              empty={search || status || priority || overdue || createdFrom || createdTo ? 'Bu filtrelere uyan iş emri yok.' : 'Henüz iş emri yok.'}
            />
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>

      {creating && <CreateWorkOrderModal onClose={() => setCreating(false)} />}
    </>
  )
}

const option = (message: string) =>
  z.custom<Option | undefined>((value) => value !== undefined, message).transform((value) => value!.id)

const schema = z.object({
  machineId: option('Makine seçilmelidir.'),
  productId: option('Ürün seçilmelidir.'),
  targetQuantity: quantityField,
  priority: z.string(),
  dueDate: optionalDay,
  note: optionalText(1000),
})

function CreateWorkOrderModal({ onClose }: { onClose: () => void }) {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const machineFilters = useMachineFilters()
  const productFilters = useProductFilters()
  const { register, control, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: { machineId: undefined, productId: undefined, targetQuantity: '', priority: 'Normal', dueDate: '', note: '' },
  })
  const { errors } = formState

  const submit = handleSubmit(async (values) => {
    try {
      const order = await api.post<WorkOrder>('/work-orders', values)
      void queryClient.invalidateQueries()
      navigate(`/work-orders/${order.id}`)
    } catch (error) {
      showServerError(error, ['machineId', 'productId', 'targetQuantity', 'dueDate', 'note'], setError)
    }
  })

  return (
    <Modal title="İş emri oluştur" onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <Controller
          control={control}
          name="machineId"
          render={({ field }) => (
            <SearchSelect label="Makine *" placeholder="Listeden seçin veya kod, ad yazın" source="machines" search={searchMachines} filters={machineFilters}
              value={field.value} onChange={field.onChange} error={errors.machineId?.message} />
          )}
        />
        <Controller
          control={control}
          name="productId"
          render={({ field }) => (
            <SearchSelect label="Ürün *" placeholder="Listeden seçin veya stok kodu, ad yazın" source="products" search={searchProducts} filters={productFilters}
              value={field.value} onChange={field.onChange} error={errors.productId?.message} />
          )}
        />
        <TextField label="Hedef miktar *" inputMode="numeric" placeholder="1000"
          error={errors.targetQuantity?.message} {...register('targetQuantity')} />
        <div className="grid gap-3 sm:grid-cols-2">
          <SelectField label="Öncelik" options={priorityLabels} {...register('priority')} />
          <TextField label="Termin" type="date" min={dayFromToday()} error={errors.dueDate?.message} {...register('dueDate')} />
        </div>
        <TextAreaField label="Not" rows={2} placeholder="Operatörün bilmesi gerekenler" error={errors.note?.message} {...register('note')} />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel="Oluştur" onClose={onClose} />
      </form>
    </Modal>
  )
}
