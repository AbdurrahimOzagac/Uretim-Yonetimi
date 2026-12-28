import type { ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'

type Props = {
  to: string
  /** Düğmenin üzerindeki yazı; ekran okuyucu için name ile birlikte okunur. */
  action: string
  name: string
  primary?: boolean
  state?: unknown
  /** Asıl düğmenin yanına eklenecek başka işlem. */
  extra?: ReactNode
  children: ReactNode
}

/** Tıklanınca kaydı açan tablo satırı. Son hücrede ne yapılacağını söyleyen görünür bir düğme bulunur. */
export default function LinkRow({ to, action, name, primary, state, extra, children }: Props) {
  const navigate = useNavigate()
  return (
    <tr
      className="group cursor-pointer hover:bg-slate-50"
      onClick={(event) => {
        // Düğmeler kendi işini yapar; metin seçen kullanıcı da başka sayfaya atılmaz.
        if ((event.target as Element).closest('a, button') || window.getSelection()?.toString()) return
        navigate(to)
      }}
    >
      {children}
      {/* Dar ekranda tablo yana kaysa da düğme görünür kalır. */}
      <td className="sticky right-0 bg-white group-hover:bg-slate-50">
        <div className="flex gap-2">
          {extra}
          <Link
            to={to}
            state={state}
            aria-label={`${name}: ${action}`}
            className={`grow rounded-md px-3 py-2 text-center font-medium whitespace-nowrap outline-offset-2 focus-visible:outline-2 focus-visible:outline-blue-600 ${
              primary ? 'bg-blue-600 text-white hover:bg-blue-700' : 'border border-slate-300 bg-white text-slate-700 hover:bg-slate-100'
            }`}
          >
            {action}
          </Link>
        </div>
      </td>
    </tr>
  )
}
