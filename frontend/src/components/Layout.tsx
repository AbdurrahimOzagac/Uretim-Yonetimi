import { NavLink, Outlet } from 'react-router'
import SystemStatusBadge from './SystemStatusBadge.tsx'

const links = [
  { to: '/', label: 'Dashboard' },
  { to: '/work-orders', label: 'İş Emirleri' },
  { to: '/machines', label: 'Makineler' },
  { to: '/products', label: 'Ürünler' },
]

export default function Layout() {
  return (
    <>
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-7xl flex-wrap items-center gap-x-6 gap-y-2 px-4 py-3">
          <span className="font-semibold">İş Emri Yönetimi</span>
          <nav className="flex flex-wrap gap-1">
            {links.map((link) => (
              <NavLink
                key={link.to}
                to={link.to}
                end={link.to === '/'}
                className={({ isActive }) =>
                  `rounded-md px-3 py-1.5 text-sm ${isActive ? 'bg-slate-900 text-white' : 'text-slate-600 hover:bg-slate-100'}`
                }
              >
                {link.label}
              </NavLink>
            ))}
          </nav>
          <div className="ml-auto">
            <SystemStatusBadge />
          </div>
        </div>
      </header>
      <main className="mx-auto max-w-7xl px-4 py-8">
        <Outlet />
      </main>
    </>
  )
}
