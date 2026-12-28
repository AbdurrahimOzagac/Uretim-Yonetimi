import type { ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import type { WorkOrder } from '../api/types.ts'

/** Tıklanınca iş emrini açan tablo satırı. Son hücrede ne yapılacağını söyleyen görünür bir düğme bulunur. */
export default function WorkOrderRow({ order, children }: { order: WorkOrder; children: ReactNode }) {
  const navigate = useNavigate()
  const path = `/work-orders/${order.id}`
  const producing = order.status === 'InProgress'

  return (
    <tr
      className="group cursor-pointer hover:bg-slate-50"
      onClick={(event) => {
        // Düğme kendi işini yapar; metin seçen kullanıcı da başka sayfaya atılmaz.
        if ((event.target as Element).closest('a') || window.getSelection()?.toString()) return
        navigate(path)
      }}
    >
      <td className="font-medium">#{order.id}</td>
      {children}
      {/* Dar ekranda tablo yana kaysa da düğme görünür kalır. */}
      <td className="sticky right-0 bg-white group-hover:bg-slate-50">
        <Link
          to={path}
          state={{ enterProduction: producing }}
          aria-label={`#${order.id} ${producing ? 'üretim gir' : 'detay'}`}
          className={`inline-block w-full rounded-md px-3 py-2 text-center font-medium whitespace-nowrap outline-offset-2 focus-visible:outline-2 focus-visible:outline-blue-600 ${
            producing ? 'bg-blue-600 text-white hover:bg-blue-700' : 'border border-slate-300 bg-white text-slate-700 hover:bg-slate-100'
          }`}
        >
          {producing ? 'Üretim gir' : 'Detay'}
        </Link>
      </td>
    </tr>
  )
}
