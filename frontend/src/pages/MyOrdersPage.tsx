import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../api/client.ts'
import type { Paged, WorkOrder } from '../api/types.ts'
import { Card, PageHeader, Pagination, QueryView } from '../components/ui.tsx'
import WorkOrderTable from '../components/WorkOrderTable.tsx'
import { usePermissions } from '../lib/session.ts'

export default function MyOrdersPage() {
  const can = usePermissions()
  return (
    <>
      <PageHeader title="İş Emirlerim" />
      {can('Produce') && (
        <Orders
          title="Bana atanan açık işler"
          filter={{ assignedToMe: true, open: true, sort: 'dueDate', desc: false }}
          empty="Size atanmış açık iş yok. Bekleyen işleri İş Emirleri sayfasında bulabilirsiniz."
        />
      )}
      {can('Plan') && <Orders title="Açtığım iş emirleri" filter={{ createdByMe: true }} empty="Henüz iş emri açmadınız." />}
    </>
  )
}

function Orders({ title, filter, empty }: { title: string; filter: Record<string, string | boolean>; empty: string }) {
  const [page, setPage] = useState(1)
  const params = { ...filter, page, pageSize: 10 }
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
            <WorkOrderTable orders={data.items} empty={empty} />
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
    </section>
  )
}
