import { useQuery } from '@tanstack/react-query'
import { api } from '../api/client.ts'
import type { Definition } from '../api/types.ts'

/** Kullanıcının yönettiği listeler: makine tipleri ve ürün kategorileri. */
export type DefinitionList = 'machine-types' | 'product-categories'

export const useDefinitions = (list: DefinitionList) =>
  useQuery({ queryKey: [list], queryFn: () => api.get<Definition[]>(`/${list}`) })

/**
 * Seçim kutuları için. Map, sunucudan gelen alfabetik sırayı korur.
 * current: kaydın bugünkü değeri. Başkası az önce eklediği için listede henüz yoksa da seçili görünür.
 */
export function toOptions(definitions: Definition[] = [], current?: { id?: number | null; name?: string | null }) {
  const options = new Map(definitions.map((d) => [String(d.id), d.name]))
  if (current?.id && current.name && !options.has(String(current.id))) options.set(String(current.id), current.name)
  return options
}
