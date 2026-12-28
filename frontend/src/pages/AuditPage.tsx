import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { api } from '../api/client.ts'
import type { AuditEntry, Paged } from '../api/types.ts'
import AuditTable from '../components/AuditTable.tsx'
import { Button, Card, ColumnFilters, ColumnInput, ColumnSelect, PageHeader, Pagination, QueryView } from '../components/ui.tsx'
import { filterValue } from '../lib/columnFilters.ts'
import { auditActionLabels, auditSubjectLabels } from '../lib/format.ts'
import { useListParams } from '../lib/useListParams.ts'

export default function AuditPage() {
  const { page, get, setPage, setFilter, clearFilters } = useListParams({ sort: '', desc: true }, [])
  const subject = get('subject') in auditSubjectLabels ? get('subject') : ''
  const action = get('action') in auditActionLabels ? get('action') : ''
  const filters = {
    subject, action, userName: get('userName'), label: get('label'), from: filterValue('date', get('from')), to: filterValue('date', get('to')),
  }
  const filtered = Object.values(filters).some(Boolean)
  const params = { page, ...filters }
  const entries = useQuery({
    queryKey: ['audit', params],
    queryFn: () => api.get<Paged<AuditEntry>>('/audit', params),
    placeholderData: keepPreviousData,
  })
  return (
    <>
      <PageHeader title="İşlem Geçmişi">
        {filtered && <Button variant="secondary" onClick={() => clearFilters(Object.keys(filters))}>Filtreleri temizle</Button>}
      </PageHeader>
      <QueryView query={entries}>
        {(data) => (
          <Card>
            <AuditTable entries={data.items} showUser filters={{
              at: (
                <ColumnFilters>
                  <ColumnInput kind="date" label="Zaman: ilk gün" value={get('from')} onChange={(value) => setFilter('from', value)} />
                  <ColumnInput kind="date" label="Zaman: son gün" value={get('to')} onChange={(value) => setFilter('to', value)} />
                </ColumnFilters>
              ),
              user: <ColumnInput label="Kişi filtresi" value={filters.userName} onChange={(value) => setFilter('userName', value)} />,
              action: <ColumnSelect label="İşlem filtresi" options={auditActionLabels} value={action} onChange={(value) => setFilter('action', value)} />,
              subject: (
                <ColumnFilters>
                  <ColumnSelect label="Kayıt türü" options={auditSubjectLabels} value={subject} onChange={(value) => setFilter('subject', value)} />
                  <ColumnInput label="Kayıt filtresi" placeholder="kod, numara, ad" value={filters.label} onChange={(value) => setFilter('label', value)} />
                </ColumnFilters>
              ),
            }} />
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
    </>
  )
}
