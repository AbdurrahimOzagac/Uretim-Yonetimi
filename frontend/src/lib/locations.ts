import { useQuery } from '@tanstack/react-query'
import { api } from '../api/client.ts'

/** "Hat 2", "Hat 10"dan önce gelir. */
export const sortLocations = (locations: (string | null)[]) =>
  [...new Set(locations.filter((location) => location !== null))].sort((a, b) => a.localeCompare(b, 'tr', { numeric: true }))

export const locationOptions = (locations: string[] = []) => new Map(locations.map((location) => [location, location]))

/** Makinelerde kullanılan konumlar. */
export const useLocations = () =>
  useQuery({ queryKey: ['machines', 'locations'], queryFn: async () => sortLocations(await api.get<string[]>('/machines/locations')) })
