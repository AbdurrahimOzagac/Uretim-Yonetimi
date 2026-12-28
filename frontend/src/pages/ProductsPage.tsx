import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Paged, Product } from '../api/types.ts'
import {
  Button, Card, ErrorMessage, FormActions, Modal, PageHeader, Pagination, QueryView, SearchInput, Table, TextField,
} from '../components/ui.tsx'
import { formatDate, formatNumber } from '../lib/format.ts'
import { codeField, nameField, showServerError } from '../lib/forms.ts'
import { useListParams } from '../lib/useListParams.ts'

const headers = [
  { label: 'Stok kodu', sort: 'stockCode' },
  { label: 'Ad', sort: 'name' },
  { label: 'Birim üretim süresi', sort: 'unitProductionSeconds' },
  { label: 'Eklenme', sort: 'createdAt' },
  'İşlem',
]
const sorts = ['stockCode', 'name', 'unitProductionSeconds', 'createdAt']
const defaultSort = { sort: 'stockCode', desc: false }

export default function ProductsPage() {
  const { page, get, setPage, setFilter, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const [editing, setEditing] = useState<Product | 'new' | null>(null)
  const search = get('search')
  const products = useQuery({
    queryKey: ['products', { page, search, ...sorting }],
    queryFn: () => api.get<Paged<Product>>('/products', { page, search, ...sorting }),
    placeholderData: keepPreviousData,
  })

  return (
    <>
      <PageHeader title="Ürünler">
        <Button onClick={() => setEditing('new')}>Ürün ekle</Button>
      </PageHeader>
      <div className="mb-4">
        <SearchInput label="Stok kodu veya ad ara" value={search} onChange={(value) => setFilter('search', value)} />
      </div>

      <QueryView query={products}>
        {(data) => (
          <Card>
            <Table
              headers={headers}
              sorting={sorting}
              onSort={toggleSort}
              empty={data.items.length === 0 && (search ? 'Bu aramaya uyan ürün yok.' : 'Henüz ürün yok.')}
            >
              {data.items.map((product) => (
                <tr key={product.id}>
                  <td className="font-medium">{product.stockCode}</td>
                  <td>{product.name}</td>
                  <td className="tabular-nums">{formatNumber(product.unitProductionSeconds)} sn</td>
                  <td className="whitespace-nowrap text-slate-600">{formatDate(product.createdAt)}</td>
                  <td>
                    <Button variant="secondary" aria-label={`${product.stockCode} düzenle`} onClick={() => setEditing(product)}>
                      Düzenle
                    </Button>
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
  unitProductionSeconds: z
    .string()
    .trim()
    .min(1, 'Süre zorunludur.')
    .regex(/^\d+([.,]\d{1,2})?$/, 'En fazla iki ondalıklı bir sayı girin (örnek: 12,5).')
    .transform((value) => Number(value.replace(',', '.')))
    .refine((value) => value > 0 && value <= 99_999_999.99, "0'dan büyük ve en fazla 99.999.999,99 olmalıdır."),
})

function ProductModal({ product, onClose }: { product: Product | null; onClose: () => void }) {
  const queryClient = useQueryClient()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: {
      stockCode: product?.stockCode ?? '',
      name: product?.name ?? '',
      unitProductionSeconds: product ? String(product.unitProductionSeconds).replace('.', ',') : '',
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
      showServerError(error, ['stockCode', 'name', 'unitProductionSeconds'], setError)
    }
  })

  return (
    <Modal title={product ? 'Ürünü düzenle' : 'Ürün ekle'} onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <TextField label="Stok kodu" placeholder="STK-001" error={errors.stockCode?.message} {...register('stockCode')} />
        <TextField label="Ad" placeholder="M8 vida" error={errors.name?.message} {...register('name')} />
        <TextField
          label="Birim üretim süresi (saniye)"
          inputMode="decimal"
          placeholder="12,5"
          hint="Bir adet üretmek için gereken süre."
          error={errors.unitProductionSeconds?.message}
          {...register('unitProductionSeconds')}
        />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel={product ? 'Kaydet' : 'Ekle'} onClose={onClose} />
      </form>
    </Modal>
  )
}
