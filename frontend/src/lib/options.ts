import { api } from '../api/client.ts'
import type { Machine, OperatorOption, Paged, Product } from '../api/types.ts'
import type { Option, OptionFilter, OptionPage } from '../components/SearchSelect.tsx'
import { toOptions, useDefinitions } from './definitions.ts'
import { machineStatusLabels, roleLabels } from './format.ts'

const pageSize = 50

const toPage = <T>(result: Paged<T>, toOption: (item: T) => Option): OptionPage => ({
  options: result.items.map(toOption),
  hasNext: result.page * result.pageSize < result.totalCount,
})

export async function searchMachines(search: string, page: number, filters: Record<string, string> = {}) {
  return toPage(await api.get<Paged<Machine>>('/machines', { ...filters, search, page, pageSize }), (m) => ({
    id: m.id,
    label: `${m.code} · ${m.name}`,
    note: m.status === 'Active' ? undefined : machineStatusLabels[m.status],
  }))
}

export async function searchProducts(search: string, page: number, filters: Record<string, string> = {}) {
  return toPage(await api.get<Paged<Product>>('/products', { ...filters, search, isActive: true, page, pageSize }), (p) => ({ id: p.id, label: `${p.stockCode} · ${p.name}` }))
}

export async function searchOperators(search: string, page: number, filters: Record<string, string> = {}) {
  return toPage(await api.get<Paged<OperatorOption>>('/users/operators', { ...filters, search, page, pageSize }), (o) => ({
    id: o.id,
    label: o.fullName,
    note: o.openOrders > 0 ? `${o.openOrders} açık iş` : undefined,
  }))
}

export const operatorFilters: OptionFilter[] = [
  { name: 'role', label: 'Rol filtresi', all: 'Tüm roller', options: { Operator: roleLabels.Operator, ShiftLead: roleLabels.ShiftLead } },
  { name: 'idle', label: 'İş yükü filtresi', all: 'İş yükü: hepsi', options: { true: 'Açık işi olmayanlar' } },
]

export function useMachineFilters(): OptionFilter[] {
  const types = useDefinitions('machine-types')
  return [
    { name: 'typeId', label: 'Makine tipi filtresi', all: 'Tüm tipler', options: toOptions(types.data) },
    { name: 'status', label: 'Makine durumu filtresi', all: 'Tüm durumlar', options: machineStatusLabels },
  ]
}

export function useProductFilters(): OptionFilter[] {
  const categories = useDefinitions('product-categories')
  return [{ name: 'categoryId', label: 'Kategori filtresi', all: 'Tüm kategoriler', options: toOptions(categories.data) }]
}
