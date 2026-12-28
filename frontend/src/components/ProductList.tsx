import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client.ts'
import type { Paged, Product } from '../api/types.ts'
import { filterValue } from '../lib/columnFilters.ts'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { formatDate, formatNumber, productActivityLabels, productUnitLabels } from '../lib/format.ts'
import { useCan } from '../lib/session.ts'
import { useListParams } from '../lib/useListParams.ts'
import ProductModal from './ProductModal.tsx'
import { Button, Card, ColumnInput, ColumnRange, ColumnSelect, Pagination, QueryView, SearchInput, StatusBadge, Table, type Header } from './ui.tsx'

const sorts = ['stockCode', 'name', 'category', 'unitProductionSeconds', 'createdAt']
const defaultSort = { sort: 'stockCode', desc: false }
const filterNames = ['search', 'stockCode', 'name', 'category', 'secondsFrom', 'secondsTo', 'isActive', 'createdFrom', 'createdTo']

/** categoryId verilirse yalnızca o kategorinin ürünleri; kategori sütunu ve filtresi gösterilmez. */
export default function ProductList({ categoryId }: { categoryId?: number }) {
  const { page, get, setPage, setFilter, clearFilters, sorting, toggleSort } = useListParams(defaultSort, sorts)
  const [editing, setEditing] = useState<Product | null>(null)
  const categories = useDefinitions('product-categories')
  const [search, stockCode, name] = [get('search'), get('stockCode'), get('name')]
  const chosenCategory = filterValue('id', get('category'))
  const isActive = get('isActive') in productActivityLabels ? get('isActive') : ''
  const filters = {
    search, stockCode, name, isActive,
    secondsFrom: filterValue('number', get('secondsFrom')), secondsTo: filterValue('number', get('secondsTo')),
    createdFrom: filterValue('date', get('createdFrom')), createdTo: filterValue('date', get('createdTo')),
    ...(categoryId === undefined && { categoryId: chosenCategory }),
  }
  const filtered = Object.values(filters).some(Boolean)
  const params = { page, ...filters, ...(categoryId !== undefined && { categoryId }), ...sorting }
  const products = useQuery({
    queryKey: ['products', params],
    queryFn: () => api.get<Paged<Product>>('/products', params),
    placeholderData: keepPreviousData,
  })
  const canPlan = useCan('Plan')

  const headers: Header[] = [
    {
      label: 'Stok kodu', sort: 'stockCode',
      filter: <ColumnInput label="Stok kodu filtresi" value={stockCode} onChange={(value) => setFilter('stockCode', value)} />,
    },
    {
      label: 'Ad', sort: 'name',
      filter: <ColumnInput label="Ad filtresi" value={name} onChange={(value) => setFilter('name', value)} />,
    },
    ...(categoryId === undefined ? [{
      label: 'Kategori', sort: 'category',
      filter: <ColumnSelect label="Kategori filtresi" options={toOptions(categories.data)} value={chosenCategory} onChange={(value) => setFilter('category', value)} />,
    }] : []),
    {
      label: 'Birim üretim süresi', sort: 'unitProductionSeconds',
      filter: <ColumnRange label="Birim üretim süresi" kind="number" name="seconds" get={get} setFilter={setFilter} />,
    },
    {
      label: 'Durum',
      filter: <ColumnSelect label="Durum filtresi" options={productActivityLabels} value={isActive} onChange={(value) => setFilter('isActive', value)} />,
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
        <SearchInput label="Stok kodu veya ad ara" value={search} onChange={(value) => setFilter('search', value)} />
        {filtered && <Button variant="secondary" onClick={() => clearFilters(filterNames)}>Filtreleri temizle</Button>}
      </div>

      <QueryView query={products}>
        {(data) => (
          <Card>
            <Table
              headers={headers}
              sorting={sorting}
              onSort={toggleSort}
              empty={data.items.length === 0 && (filtered ? 'Bu filtrelere uyan ürün yok.' : 'Henüz ürün yok.')}
            >
              {data.items.map((product) => (
                <tr key={product.id}>
                  <td className="font-medium whitespace-nowrap">{product.stockCode}</td>
                  <td>
                    {product.name}
                    {product.description && <div className="max-w-xs truncate text-slate-500" title={product.description}>{product.description}</div>}
                  </td>
                  {categoryId === undefined && (
                    <td>{product.categoryId ? <Link to={`/product-categories/${product.categoryId}`} className="text-blue-700 underline underline-offset-2">{product.category}</Link> : '—'}</td>
                  )}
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

      {editing && <ProductModal product={editing} onClose={() => setEditing(null)} />}
    </>
  )
}
