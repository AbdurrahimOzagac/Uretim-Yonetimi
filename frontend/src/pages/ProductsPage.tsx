import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Paged, Product } from '../api/types.ts'
import {
  Button, Card, ErrorMessage, FilterSelect, FormActions, Modal, PageHeader, Pagination, QueryView, SearchInput, SelectField, StatusBadge,
  Table, TextAreaField, TextField,
} from '../components/ui.tsx'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { formatDate, formatNumber, productUnitLabels } from '../lib/format.ts'
import { codeField, nameField, optionalId, optionalText, showServerError } from '../lib/forms.ts'
import { useCan } from '../lib/session.ts'
import { useListParams } from '../lib/useListParams.ts'

const headers = [
  { label: 'Stok kodu', sort: 'stockCode' },
  { label: 'Ad', sort: 'name' },
  { label: 'Kategori', sort: 'category' },
  { label: 'Birim üretim süresi', sort: 'unitProductionSeconds' },
  'Durum',
  { label: 'Eklenme', sort: 'createdAt' },
  'İşlem',
]
const sorts = ['stockCode', 'name', 'category', 'unitProductionSeconds', 'createdAt']
const defaultSort = { sort: 'stockCode', desc: false }
const activity = { true: 'Aktif', false: 'Pasif' }

export default function ProductsPage() {
  const { page, get, setPage, setFilter, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const [editing, setEditing] = useState<Product | 'new' | null>(null)
  const categories = useDefinitions('product-categories')
  const search = get('search')
  const categoryId = /^\d{1,9}$/.test(get('category')) ? get('category') : ''
  const isActive = get('isActive') in activity ? get('isActive') : ''
  const params = { page, search, categoryId, isActive, ...sorting }
  const products = useQuery({
    queryKey: ['products', params],
    queryFn: () => api.get<Paged<Product>>('/products', params),
    placeholderData: keepPreviousData,
  })
  const canPlan = useCan('Plan')

  return (
    <>
      <PageHeader title="Ürünler">
        {canPlan && <Button onClick={() => setEditing('new')}>Ürün ekle</Button>}
      </PageHeader>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <SearchInput label="Stok kodu veya ad ara" value={search} onChange={(value) => setFilter('search', value)} />
        <FilterSelect label="Kategori filtresi" all="Tüm kategoriler" options={toOptions(categories.data)} value={categoryId} onChange={(value) => setFilter('category', value)} />
        <FilterSelect label="Durum filtresi" all="Tüm durumlar" options={activity} value={isActive} onChange={(value) => setFilter('isActive', value)} />
      </div>

      <QueryView query={products}>
        {(data) => (
          <Card>
            <Table
              headers={headers}
              sorting={sorting}
              onSort={toggleSort}
              empty={data.items.length === 0 && (search || categoryId || isActive ? 'Bu filtrelere uyan ürün yok.' : 'Henüz ürün yok.')}
            >
              {data.items.map((product) => (
                <tr key={product.id}>
                  <td className="font-medium whitespace-nowrap">{product.stockCode}</td>
                  <td>
                    {product.name}
                    {product.description && <div className="max-w-xs truncate text-slate-500" title={product.description}>{product.description}</div>}
                  </td>
                  <td>{product.category ?? '—'}</td>
                  <td className="whitespace-nowrap tabular-nums">
                    {formatNumber(product.unitProductionSeconds)} sn / {productUnitLabels[product.unit]}
                  </td>
                  <td><StatusBadge status={product.isActive ? 'Active' : 'Passive'} /></td>
                  <td className="whitespace-nowrap text-slate-600">{formatDate(product.createdAt)}</td>
                  <td>
                    {canPlan && (
                      <Button variant="secondary" aria-label={`${product.stockCode}: Düzenle`} onClick={() => setEditing(product)}>
                        Düzenle
                      </Button>
                    )}
                  </td>
                </tr>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>

      {editing && <ProductModal product={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </>
  )
}

const schema = z.object({
  stockCode: codeField,
  name: nameField,
  categoryId: optionalId,
  unit: z.string(),
  description: optionalText(1000),
  unitProductionSeconds: z
    .string()
    .trim()
    .min(1, 'Süre zorunludur.')
    .regex(/^\d+([.,]\d{1,2})?$/, 'En fazla iki ondalıklı bir sayı girin (örnek: 12,5).')
    .transform((value) => Number(value.replace(',', '.')))
    .refine((value) => value > 0 && value <= 99_999_999.99, "0'dan büyük ve en fazla 99.999.999,99 olmalıdır."),
  isActive: z.string().transform((value) => value === 'true'),
})

type ProductModalProps = { product: Product | null; onClose: () => void }

function ProductModal(props: ProductModalProps) {
  const categories = useDefinitions('product-categories')
  return (
    <Modal title={props.product ? 'Ürünü düzenle' : 'Ürün ekle'} onClose={props.onClose}>
      {/* Form, liste gelmeden açılmaz; yoksa kayıtlı kategori seçili görünmez ve kaydedince silinirdi. */}
      <QueryView query={categories}>{(data) => <ProductForm {...props} categories={toOptions(data, { id: props.product?.categoryId, name: props.product?.category })} />}</QueryView>
    </Modal>
  )
}

function ProductForm({ product, categories, onClose }: ProductModalProps & { categories: Map<string, string> }) {
  const queryClient = useQueryClient()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: {
      stockCode: product?.stockCode ?? '',
      name: product?.name ?? '',
      categoryId: String(product?.categoryId ?? ''),
      unit: product?.unit ?? 'Piece',
      description: product?.description ?? '',
      unitProductionSeconds: product ? String(product.unitProductionSeconds).replace('.', ',') : '',
      isActive: String(product?.isActive ?? true),
    },
  })
  const { errors } = formState

  const submit = handleSubmit(async (values) => {
    try {
      if (product) await api.put(`/products/${product.id}`, values)
      else await api.post('/products', values)
      void queryClient.invalidateQueries()
      onClose()
    } catch (error) {
      showServerError(error, ['stockCode', 'name', 'categoryId', 'description', 'unitProductionSeconds'], setError)
    }
  })

  return (
      <form onSubmit={submit} noValidate className="space-y-3">
        <div className="grid gap-3 sm:grid-cols-2">
          <TextField label="Stok kodu *" placeholder="STK-001" error={errors.stockCode?.message} {...register('stockCode')} />
          <SelectField label="Kategori" options={categories} placeholder="Seçilmedi" error={errors.categoryId?.message} {...register('categoryId')} />
        </div>
        <TextField label="Ad *" placeholder="M8 vida" error={errors.name?.message} {...register('name')} />
        <div className="grid gap-3 sm:grid-cols-2">
          <TextField
            label="Birim üretim süresi (sn) *"
            inputMode="decimal"
            placeholder="12,5"
            error={errors.unitProductionSeconds?.message}
            {...register('unitProductionSeconds')}
          />
          <SelectField label="Birim" options={productUnitLabels} {...register('unit')} />
        </div>
        <TextAreaField label="Açıklama" rows={2} error={errors.description?.message} {...register('description')} />
        <SelectField label="Durum" options={activity} hint="Pasif ürüne yeni iş emri açılamaz; eski işler etkilenmez." {...register('isActive')} />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel={product ? 'Kaydet' : 'Ekle'} onClose={onClose} />
      </form>
  )
}
