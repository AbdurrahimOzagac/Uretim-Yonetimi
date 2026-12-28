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
  Button, Card, ColumnFilters, ColumnInput, ColumnRange, ColumnSelect, ErrorMessage, FilterCheckbox, FormActions, Modal, PageHeader, Pagination,
  QueryView, SearchInput, SelectField, TextAreaField, TextField,
} from '../components/ui.tsx'
import WorkOrderTable from '../components/WorkOrderTable.tsx'
import { filterValue } from '../lib/columnFilters.ts'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { dayFromToday, priorityLabels, workOrderStatusLabels } from '../lib/format.ts'
import { optionalDay, optionalText, quantityField, showServerError } from '../lib/forms.ts'
import { locationOptions, useLocations } from '../lib/locations.ts'
import { searchMachines, searchProducts, useMachineFilters, useProductFilters } from '../lib/options.ts'
import { useCan } from '../lib/session.ts'
import { useListParams } from '../lib/useListParams.ts'

const sorts = ['id', 'machine', 'product', 'priority', 'dueDate', 'status', 'progress']
const defaultSort = { sort: 'id', desc: true }
const filterNames = [
  'search', 'status', 'priority', 'overdue', 'unassigned', 'createdFrom', 'createdTo', 'machine', 'type', 'location', 'product', 'category',
  'operator', 'dueFrom', 'dueTo',
]
// Duraklatılan iş kayıtta "bekliyor"dur ama ekranda ayrı görünür; filtrede de ayrı seçilir.
const statusOptions = { ...workOrderStatusLabels, Paused: 'Duraklatıldı' }

export default function WorkOrdersPage() {
  const { page, get, setPage, setFilter, clearFilters, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const canPlan = useCan('Plan')
  const [creating, setCreating] = useState(false)
  const types = useDefinitions('machine-types')
  const categories = useDefinitions('product-categories')
  const locations = useLocations()
  const status = get('status') in statusOptions ? get('status') : ''
  const priority = get('priority') in priorityLabels ? get('priority') : ''
  const flag = (name: string) => (get(name) === 'true' ? 'true' : '')
  const day = (name: string) => filterValue('date', get(name))
  const [typeId, categoryId] = [filterValue('id', get('type')), filterValue('id', get('category'))]
  const filters = {
    search: get('search'), priority, status: status === 'Paused' ? '' : status, paused: status === 'Paused' ? 'true' : '',
    overdue: flag('overdue'), unassigned: flag('unassigned'), createdFrom: day('createdFrom'), createdTo: day('createdTo'),
    dueFrom: day('dueFrom'), dueTo: day('dueTo'), machine: get('machine'), typeId, location: get('location'),
    product: get('product'), categoryId, operator: get('operator'),
  }
  const filtered = Object.values(filters).some(Boolean)
  const params = { page, ...filters, ...sorting }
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
        <SearchInput label="Numara, makine veya ürün ara" value={get('search')} onChange={(value) => setFilter('search', value)} />
        <FilterCheckbox label="Gecikenler" checked={filters.overdue !== ''} onChange={(checked) => setFilter('overdue', checked ? 'true' : '')} />
        <FilterCheckbox label="Operatörü atanmamış" checked={filters.unassigned !== ''} onChange={(checked) => setFilter('unassigned', checked ? 'true' : '')} />
        {filtered && <Button variant="secondary" onClick={() => clearFilters(filterNames)}>Filtreleri temizle</Button>}
      </div>

      <QueryView query={orders}>
        {(data) => (
          <Card>
            <WorkOrderTable
              orders={data.items}
              sorting={sorting}
              onSort={toggleSort}
              filters={{
                id: <ColumnRange label="Açılış" kind="date" name="created" get={get} setFilter={setFilter} />,
                machine: (
                  <ColumnFilters>
                    <ColumnInput label="Makine filtresi" value={get('machine')} onChange={(value) => setFilter('machine', value)} />
                    <ColumnSelect label="Makine tipi filtresi" all="Tip" options={toOptions(types.data)} value={typeId} onChange={(value) => setFilter('type', value)} />
                    <ColumnSelect label="Konum filtresi" all="Konum" options={locationOptions(locations.data)} value={get('location')} onChange={(value) => setFilter('location', value)} />
                  </ColumnFilters>
                ),
                product: (
                  <ColumnFilters>
                    <ColumnInput label="Ürün filtresi" value={get('product')} onChange={(value) => setFilter('product', value)} />
                    <ColumnSelect label="Kategori filtresi" all="Kategori" options={toOptions(categories.data)} value={categoryId} onChange={(value) => setFilter('category', value)} />
                  </ColumnFilters>
                ),
                priority: <ColumnSelect label="Öncelik filtresi" options={priorityLabels} value={priority} onChange={(value) => setFilter('priority', value)} />,
                dueDate: <ColumnRange label="Termin" kind="date" name="due" get={get} setFilter={setFilter} />,
                status: (
                  <ColumnFilters>
                    <ColumnSelect label="Durum filtresi" options={statusOptions} value={status} onChange={(value) => setFilter('status', value)} />
                    <ColumnInput label="Operatör filtresi" placeholder="operatör" value={get('operator')} onChange={(value) => setFilter('operator', value)} />
                  </ColumnFilters>
                ),
              }}
              empty={filtered ? 'Bu filtrelere uyan iş emri yok.' : 'Henüz iş emri yok.'}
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
