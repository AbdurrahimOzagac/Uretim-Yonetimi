import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../api/client.ts'
import type { AuditEntry, Paged } from '../api/types.ts'
import AuditTable from '../components/AuditTable.tsx'
import PasswordForm from '../components/PasswordForm.tsx'
import { Card, Facts, PageHeader, Pagination, QueryView } from '../components/ui.tsx'
import { roleLabels } from '../lib/format.ts'
import { useMe } from '../lib/session.ts'

export default function AccountPage() {
  const { data: me } = useMe()
  const [page, setPage] = useState(1)
  const activity = useQuery({
    queryKey: ['activity', page],
    queryFn: () => api.get<Paged<AuditEntry>>('/auth/activity', { page, pageSize: 10 }),
    placeholderData: keepPreviousData,
  })
  if (!me) return null
  return (
    <>
      <PageHeader title="Hesabım" />
      <div className="grid items-start gap-6 lg:grid-cols-2">
        <Card className="p-5">
          <h2 className="mb-4 font-semibold">Bilgilerim</h2>
          <Facts items={{ 'Ad soyad': me.fullName, 'Kullanıcı adı': me.userName, Roller: me.roles.map((role) => roleLabels[role]).join(', ') }} />
          <p className="mt-4 text-sm text-slate-500">Adınızı ve rollerinizi sistem yöneticisi değiştirir.</p>
        </Card>
        <Card className="p-5">
          <h2 className="mb-4 font-semibold">Şifre</h2>
          <PasswordForm />
        </Card>
      </div>
      <h2 className="mt-8 mb-3 text-lg font-semibold">Son işlemlerim</h2>
      <QueryView query={activity}>
        {(data) => (
          <Card>
            <AuditTable entries={data.items} />
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
    </>
  )
}
