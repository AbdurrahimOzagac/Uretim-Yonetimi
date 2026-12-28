import { useMutation, useQuery, useQueryClient, type QueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { ApiError, api } from '../api/client.ts'
import type { Me, Permission } from '../api/types.ts'

/** Giriş yapmış kullanıcı; null ise oturum yok. */
export const useMe = () =>
  useQuery({
    queryKey: ['me'],
    queryFn: () =>
      api.get<Me>('/auth/me').catch((error) => {
        if (error instanceof ApiError && error.status === 401) return null
        throw error
      }),
    staleTime: 60_000,
  })

/** Yetkiyi sunucu belirler; arayüz yalnızca kullanılamayacak düğmeleri gizler. */
export function usePermissions() {
  const { data } = useMe()
  return (permission: Permission) => data?.permissions.includes(permission) ?? false
}

export const useCan = (permission: Permission) => usePermissions()(permission)

/** Oturumu kapatır ve önceki kullanıcının verilerini bellekten siler; sıradaki kişi onları görmez. */
export function endSession(client: QueryClient) {
  client.setQueryData(['me'], null)
  client.removeQueries({ predicate: (query) => query.queryKey[0] !== 'me' })
}

/**
 * "Kullanıcı değiştir" ve "Çıkış". Sıradaki kişi kendi açılış sayfasından başlar; öncekinin sayfasında kalsaydı
 * yetkisi olmayan bir ekranla karşılaşabilirdi.
 */
export function useLogout() {
  const client = useQueryClient()
  const navigate = useNavigate()
  return useMutation({
    mutationFn: () => api.post('/auth/logout'),
    onSuccess: () => {
      void navigate('/')
      endSession(client)
    },
  })
}

/** Kullanıcının açılış sayfası. */
export const homeOf = (me: Me) =>
  me.permissions.includes('ViewReports') ? '/dashboard'
  : me.permissions.includes('Produce') ? '/my-orders'
  : me.permissions.includes('ManageUsers') ? '/users'
  : '/work-orders'
