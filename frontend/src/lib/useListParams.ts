import { useSearchParams } from 'react-router'

/** Sayfa, arama ve filtreleri adres çubuğunda tutar: yenileyince veya geri gelince kaybolmaz. */
export type SortState = { sort: string; desc: boolean }

/** defaultSort: adreste sıralama yoksa kullanılan sütun ve yön. sorts: izin verilen sütunlar. */
export function useListParams(defaultSort: SortState, sorts: string[]) {
  const [params, setSearchParams] = useSearchParams()
  // Art arda iki değişiklikte React Router ikisine de eski adresi verir ve ilki kaybolurdu; en güncel adres okunur.
  const setParams = (change: (current: URLSearchParams) => URLSearchParams, options?: { replace: boolean }) =>
    setSearchParams(change(new URLSearchParams(window.location.search)), options)
  const page = Number(params.get('page'))

  // Elle bozulmuş adres hata vermesin; tanınmayan sütunda varsayılana dönülür.
  const requested = params.get('sort') ?? ''
  const sorting = sorts.includes(requested) ? { sort: requested, desc: params.get('desc') === 'true' } : defaultSort

  return {
    sorting,
    /** Aynı sütuna tekrar basınca yön değişir, yeni sütun artan sırayla başlar. */
    toggleSort: (sort: string) =>
      setParams(
        (current) => {
          current.set('sort', sort)
          current.set('desc', String(sort === sorting.sort && !sorting.desc))
          current.delete('page')
          return current
        },
        { replace: true },
      ),
    page: Number.isInteger(page) && page >= 1 && page <= 1_000_000 ? page : 1,
    get: (name: string) => params.get(name) ?? '',
    setPage: (next: number) =>
      setParams((current) => {
        current.set('page', String(next))
        return current
      }),
    clearFilters: (names: string[]) =>
      setParams(
        (current) => {
          for (const name of [...names, 'page']) current.delete(name)
          return current
        },
        { replace: true },
      ),
    /** Filtre değişince ilk sayfaya dönülür. */
    setFilter: (name: string, value: string) =>
      setParams(
        (current) => {
          if (value) current.set(name, value)
          else current.delete(name)
          current.delete('page')
          return current
        },
        { replace: true },
      ),
  }
}
