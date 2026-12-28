import { Link, NavLink, Outlet } from 'react-router'
import type { Me, Permission } from '../api/types.ts'
import { roleLabels } from '../lib/format.ts'
import { useLogout } from '../lib/session.ts'
import { Icon, type IconName } from './icons.tsx'
import SystemStatusBadge from './SystemStatusBadge.tsx'

/** needs: bu yetkilerden biri olan kullanıcıya görünür. */
const links: { to: string; label: string; icon: IconName; needs: Permission[] }[] = [
  { to: '/dashboard', label: 'Dashboard', icon: 'dashboard', needs: ['ViewReports'] },
  { to: '/reports', label: 'Raporlar', icon: 'reports', needs: ['ViewReports'] },
  { to: '/my-orders', label: 'İş Emirlerim', icon: 'tasks', needs: ['Produce', 'Plan'] },
  { to: '/work-orders', label: 'İş Emirleri', icon: 'orders', needs: ['View'] },
  { to: '/machines', label: 'Makineler', icon: 'machines', needs: ['View'] },
  { to: '/live', label: 'Canlı İzleme', icon: 'live', needs: ['Monitor'] },
  { to: '/machine-types', label: 'Makine Tipleri', icon: 'types', needs: ['ManageMachines'] },
  { to: '/products', label: 'Ürünler', icon: 'products', needs: ['View'] },
  { to: '/product-categories', label: 'Ürün Kategorileri', icon: 'categories', needs: ['Plan'] },
  { to: '/users', label: 'Kullanıcılar', icon: 'users', needs: ['ManageUsers'] },
  { to: '/audit', label: 'İşlem Geçmişi', icon: 'history', needs: ['ViewAudit'] },
]

const initials = (name: string) =>
  name.split(/\s+/).map((word) => word[0]).slice(0, 2).join('').toLocaleUpperCase('tr')

export default function Layout({ me }: { me: Me }) {
  const logout = useLogout()
  const itemClass = 'flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium outline-offset-2 transition-colors focus-visible:outline-2 focus-visible:outline-blue-400'

  return (
    <div className="min-h-dvh lg:flex">
      <aside className="flex flex-col print:hidden bg-slate-900 px-3 py-4 text-slate-300 lg:sticky lg:top-0 lg:h-dvh lg:w-60 lg:shrink-0">
        <Brand className="mb-4 px-3 lg:mb-8" />
        <nav aria-label="Ana menü" className="flex flex-wrap gap-1 lg:flex-col">
          {links.filter((link) => link.needs.some((p) => me.permissions.includes(p))).map((link) => (
            <NavLink
              key={link.to}
              to={link.to}
              className={({ isActive }) => `${itemClass} ${isActive ? 'bg-blue-600 text-white' : 'hover:bg-white/10 hover:text-white'}`}
            >
              <Icon name={link.icon} />
              {link.label}
            </NavLink>
          ))}
        </nav>
        <div className="mt-4 space-y-1 border-t border-white/10 pt-3 lg:mt-auto">
          <Link to="/account" className={`${itemClass} hover:bg-white/10`}>
            <span className="grid size-9 shrink-0 place-items-center rounded-full bg-blue-600 text-xs font-semibold text-white">{initials(me.fullName)}</span>
            <span className="min-w-0">
              <span className="block truncate text-white">{me.fullName}</span>
              <span className="block truncate text-xs font-normal text-slate-400">
                {me.roles.length > 2 ? `${me.roles.length} rol` : me.roles.map((role) => roleLabels[role]).join(', ')}
              </span>
            </span>
          </Link>
          <button type="button" disabled={logout.isPending} onClick={() => logout.mutate()} className={`${itemClass} w-full cursor-pointer hover:bg-white/10 hover:text-white`}>
            <Icon name="logout" />
            Kullanıcı değiştir
          </button>
          {logout.error && <p role="alert" className="px-3 text-xs text-red-300">{logout.error.message}</p>}
          <div className="px-3 pt-2"><SystemStatusBadge /></div>
        </div>
      </aside>
      <main className="min-w-0 grow print:p-0! px-4 py-6 lg:px-8 lg:py-8">
        <div className="mx-auto max-w-7xl"><Outlet /></div>
      </main>
    </div>
  )
}

export function Brand({ className = '' }: { className?: string }) {
  return (
    <div className={`flex items-center gap-3 ${className}`}>
      <span className="grid size-9 place-items-center rounded-lg bg-blue-600 text-white"><Icon name="machines" /></span>
      <span className="leading-tight font-semibold text-white">
        Üretim Yönetimi
        <span className="block text-xs font-normal text-slate-400">İş emri takip sistemi</span>
      </span>
    </div>
  )
}
