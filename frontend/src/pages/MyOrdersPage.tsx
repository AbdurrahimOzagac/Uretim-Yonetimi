import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../api/client.ts'
import type { Paged, WorkOrder } from '../api/types.ts'
import { Card, ColumnSelect, PageHeader, Pagination, QueryView } from '../components/ui.tsx'
import WorkOrderTable from '../components/WorkOrderTable.tsx'
import { workOrderStatusLabels } from '../lib/format.ts'
import { usePermissions } from '../lib/session.ts'
import { useLocalSort } from '../lib/sorting.ts'
import type { SortState } from '../lib/useListParams.ts'

export default function MyOrdersPage() {
  const can = usePermissions()
  return (
    <>
      <PageHeader title="İş Emirlerim" />
      {can('Produce') && (
        <Orders
          title="Bana atanan açık işler"
          filter={{ assignedToMe: true, open: true }}
          sort={{ sort: 'dueDate', desc: false }}
          empty="Size atanmış açık iş yok. Bekleyen işleri İş Emirleri sayfasında bulabilirsiniz."
        />
      )}
      {can('Plan') && <Orders title="Açtığım iş emirleri" filter={{ createdByMe: true }} sort={{ sort: 'id', desc: true }} byStatus empty="Henüz iş emri açmadınız." />}
    </>
  )
}

function Orders({ title, filter, sort, byStatus, empty }: {
  title: string
  filter: Record<string, boolean>
  sort: SortState
  /** Biten işler de listeleniyorsa duruma göre süzülebilir. */
  byStatus?: boolean
  empty: string
}) {
  const [page, setPage] = useState(1)
  const [status, setStatus] = useState('')
  const { sorting, toggleSort } = useLocalSort(sort)
  const params = { ...filter, status, page, pageSize: 10, ...sorting }
  const orders = useQuery({
    queryKey: ['work-orders', params],
    queryFn: () => api.get<Paged<WorkOrder>>('/work-orders', params),
    placeholderData: keepPreviousData,
    refetchInterval: 30_000,
  })
  return (
    <section className="mb-8">
      <h2 className="mb-3 text-lg font-semibold">{title}</h2>
      <QueryView query={orders}>
        {(data) => (
          <Card>
            <WorkOrderTable orders={data.items} sorting={sorting} onSort={(column) => { toggleSort(column); setPage(1) }}
              filters={!byStatus ? undefined : { status: <ColumnSelect label="Durum filtresi" options={workOrderStatusLabels} value={status} onChange={(value) => { setStatus(value); setPage(1) }} /> }}
              empty={status ? 'Bu durumda iş emri yok.' : empty} />
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
    </section>
  )
}
