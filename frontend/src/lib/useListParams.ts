import { useSearchParams } from 'react-router'

/** Sayfa, arama ve filtreleri adres çubuğunda tutar: yenileyince veya geri gelince kaybolmaz. */
export function useListParams() {
  const [params, setParams] = useSearchParams()
  const page = Number(params.get('page'))

  return {
    page: Number.isInteger(page) && page >= 1 && page <= 1_000_000 ? page : 1,
    get: (name: string) => params.get(name) ?? '',
    setPage: (next: number) =>
      setParams((current) => {
        current.set('page', String(next))
        return current
      }),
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
