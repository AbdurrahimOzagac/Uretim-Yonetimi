import type { ReactNode } from 'react'
import type { WorkOrder } from '../api/types.ts'
import { formatDate } from '../lib/format.ts'
import type { SortState } from '../lib/useListParams.ts'
import { useCan } from '../lib/session.ts'
import LinkRow from './LinkRow.tsx'
import { DateWarning, Priority, Progress, StatusBadge, Table } from './ui.tsx'

const columns = [
  { label: 'No', sort: 'id' },
  { label: 'Makine', sort: 'machine' },
  { label: 'Ürün', sort: 'product' },
  { label: 'Öncelik', sort: 'priority' },
  { label: 'Termin', sort: 'dueDate' },
  { label: 'Durum', sort: 'status' },
  { label: 'İlerleme', sort: 'progress' },
]

type Props = {
  orders: WorkOrder[]
  empty: string
  /** Verilmezse başlıklar sıralanamaz. */
  sorting?: SortState
  onSort?: (sort: string) => void
  /** Sütun başlıklarının altındaki filtreler; anahtar, sütunun sıralama adıdır. */
  filters?: Record<string, ReactNode>
}

export default function WorkOrderTable({ orders, empty, sorting, onSort, filters }: Props) {
  const canProduce = useCan('Produce')
  return (
    <Table
      headers={[...(onSort ? columns.map((column) => ({ ...column, filter: filters?.[column.sort] })) : columns.map((column) => column.label)), 'İşlem']}
      sorting={sorting}
      onSort={onSort}
      empty={orders.length === 0 && empty}
    >
      {orders.map((order) => {
        const producing = canProduce && order.status === 'InProgress'
        return (
          <LinkRow
            key={order.id}
            to={`/work-orders/${order.id}`}
            name={`#${order.id}`}
            action={producing ? 'Üretim gir' : 'Detay'}
            primary={producing}
            state={{ enterProduction: producing }}
          >
            <td className="whitespace-nowrap">
              <span className="font-medium">#{order.id}</span>
              <div className="text-xs text-slate-500">{formatDate(order.createdAt)}</div>
            </td>
            <td>
              {order.machineCode}
              <div className="text-slate-500">{order.machineName}</div>
            </td>
            <td>
              {order.productStockCode}
              <div className="text-slate-500">{order.productName}</div>
            </td>
            <td><Priority value={order.priority} /></td>
            <td><DateWarning date={order.dueDate} warning={order.isOverdue && 'Gecikti'} /></td>
            <td>
              <StatusBadge status={order.status} paused={order.isPaused} />
              {order.assignedToName && <div className="mt-1 text-xs whitespace-nowrap text-slate-500">{order.assignedToName}</div>}
            </td>
            <td><Progress produced={order.producedQuantity} target={order.targetQuantity} /></td>
          </LinkRow>
        )
      })}
    </Table>
  )
}
