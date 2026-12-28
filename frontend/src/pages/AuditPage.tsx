import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { api } from '../api/client.ts'
import type { AuditEntry, Paged } from '../api/types.ts'
import AuditTable from '../components/AuditTable.tsx'
import { Card, FilterSelect, PageHeader, Pagination, QueryView } from '../components/ui.tsx'
import { auditSubjectLabels } from '../lib/format.ts'
import { useListParams } from '../lib/useListParams.ts'

export default function AuditPage() {
  const { page, get, setPage, setFilter } = useListParams({ sort: '', desc: true }, [])
  const subject = get('subject') in auditSubjectLabels ? get('subject') : ''
  const params = { page, subject }
  const entries = useQuery({
    queryKey: ['audit', params],
    queryFn: () => api.get<Paged<AuditEntry>>('/audit', params),
    placeholderData: keepPreviousData,
  })
  return (
    <>
      <PageHeader title="İşlem Geçmişi" />
      <div className="mb-4">
        <FilterSelect label="Kayıt türü" all="Tüm kayıtlar" options={auditSubjectLabels} value={subject} onChange={(value) => setFilter('subject', value)} />
      </div>
      <QueryView query={entries}>
        {(data) => (
          <Card>
            <AuditTable entries={data.items} showUser />
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
    </>
  )
}
