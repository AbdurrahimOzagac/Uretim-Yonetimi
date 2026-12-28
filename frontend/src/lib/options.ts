import { api } from '../api/client.ts'
import type { Machine, Paged, Product } from '../api/types.ts'
import type { Option, OptionPage } from '../components/SearchSelect.tsx'
import { formatNumber, machineStatusLabels } from './format.ts'

const pageSize = 50

const toPage = <T>(result: Paged<T>, toOption: (item: T) => Option): OptionPage => ({
  options: result.items.map(toOption),
  total: formatNumber(result.totalCount) + (result.hasMore ? '+' : ''),
  hasNext: result.page * result.pageSize < result.totalCount,
})

export async function searchMachines(search: string, page: number) {
  return toPage(await api.get<Paged<Machine>>('/machines', { search, page, pageSize }), (m) => ({
    id: m.id,
    label: `${m.code} · ${m.name}`,
    note: m.status === 'Active' ? undefined : machineStatusLabels[m.status],
  }))
}

export async function searchProducts(search: string, page: number) {
  return toPage(await api.get<Paged<Product>>('/products', { search, isActive: true, page, pageSize }), (p) => ({ id: p.id, label: `${p.stockCode} · ${p.name}` }))
}
