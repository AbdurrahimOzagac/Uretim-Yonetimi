import { useState } from 'react'
import type { SortState } from './useListParams.ts'

/** Aynı sütuna tekrar basınca yön değişir, yeni sütun kendi doğal yönüyle başlar. */
export const nextSort = (current: SortState, sort: string, descFirst = false): SortState =>
  ({ sort, desc: current.sort === sort ? !current.desc : descFirst })

/** Adres çubuğuna yazılmayan sıralama: sayfanın içindeki küçük tablolar için. */
export function useLocalSort(initial: SortState, descFirst = false) {
  const [sorting, setSorting] = useState(initial)
  return { sorting, toggleSort: (sort: string) => setSorting(nextSort(sorting, sort, descFirst)) }
}

/** Hepsi zaten indirilmiş satırları sıralar. Değeri olmayanlar iki yönde de sonda kalır. */
export function sortRows<T>(rows: T[], value: (row: T) => string | number | null, desc: boolean): T[] {
  return [...rows].sort((a, b) => {
    const [x, y] = [value(a), value(b)]
    if (x === null || y === null) return x === y ? 0 : x === null ? 1 : -1
    const order = typeof x === 'string' ? x.localeCompare(String(y), 'tr', { numeric: true }) : x - Number(y)
    return desc ? -order : order
  })
}
