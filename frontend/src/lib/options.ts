import { api } from '../api/client.ts'
import type { Machine, Paged, Product } from '../api/types.ts'
import type { Option } from '../components/SearchSelect.tsx'
import { machineStatusLabels } from './format.ts'

export async function searchMachines(search: string): Promise<Option[]> {
  const { items } = await api.get<Paged<Machine>>('/machines', { search })
  return items.map((m) => ({
    id: m.id,
    label: `${m.code} · ${m.name}`,
    note: m.status === 'Active' ? undefined : machineStatusLabels[m.status],
  }))
}

export async function searchProducts(search: string): Promise<Option[]> {
  const { items } = await api.get<Paged<Product>>('/products', { search, isActive: true })
  return items.map((p) => ({ id: p.id, label: `${p.stockCode} · ${p.name}` }))
}
