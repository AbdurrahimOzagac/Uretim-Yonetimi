import { lazy, Suspense, type ReactNode } from 'react'
import { Navigate, Route, Routes } from 'react-router'
import type { Permission } from './api/types.ts'
import Layout from './components/Layout.tsx'
import { PageHeader, QueryView } from './components/ui.tsx'
import { homeOf, useMe } from './lib/session.ts'
import AccountPage from './pages/AccountPage.tsx'
import AuditPage from './pages/AuditPage.tsx'
import LivePage from './pages/LivePage.tsx'
import LoginPage, { FirstPasswordPage, NoRolePage } from './pages/LoginPage.tsx'
import MachineDetailPage from './pages/MachineDetailPage.tsx'
import DefinitionsPage, { DefinitionDetailPage } from './pages/DefinitionsPage.tsx'
import MachinesPage from './pages/MachinesPage.tsx'
import MyOrdersPage from './pages/MyOrdersPage.tsx'
import ProductsPage from './pages/ProductsPage.tsx'
import UsersPage from './pages/UsersPage.tsx'
import WorkOrderDetailPage from './pages/WorkOrderDetailPage.tsx'
import WorkOrdersPage from './pages/WorkOrdersPage.tsx'

// Grafik kütüphanesi büyük olduğu için yalnızca bu sayfalar açılınca indirilir.
const DashboardPage = lazy(() => import('./pages/DashboardPage.tsx'))
const LiveDetailPage = lazy(() => import('./pages/LiveDetailPage.tsx'))
const ReportsPage = lazy(() => import('./pages/ReportsPage.tsx'))
const loading = <p className="text-slate-500">Yükleniyor…</p>

export default function App() {
  const session = useMe()
  return (
    <QueryView query={session}>
      {(me) => {
        // Giriş ekranı adresi değiştirmez: girince kullanıcı açmak istediği sayfada kalır.
        if (!me) return <LoginPage />
        if (me.mustChangePassword) return <FirstPasswordPage />
        if (me.permissions.length === 0) return <NoRolePage />

        const guard = (permission: Permission, page: ReactNode) =>
          me.permissions.includes(permission) ? page : <PageHeader title="Bu sayfayı görme yetkiniz yok" />
        return (
          <Routes>
            <Route element={<Layout me={me} />}>
              <Route index element={<Navigate to={homeOf(me)} replace />} />
              <Route path="dashboard" element={guard('ViewReports', <Suspense fallback={loading}><DashboardPage /></Suspense>)} />
              <Route path="reports" element={guard('ViewReports', <Suspense fallback={loading}><ReportsPage /></Suspense>)} />
              <Route path="my-orders" element={<MyOrdersPage />} />
              <Route path="work-orders" element={<WorkOrdersPage />} />
              <Route path="work-orders/:id" element={<WorkOrderDetailPage />} />
              <Route path="machines" element={<MachinesPage />} />
              <Route path="machines/:id" element={<MachineDetailPage />} />
              <Route path="live" element={guard('Monitor', <LivePage />)} />
              <Route path="live/:id" element={guard('Monitor', <Suspense fallback={loading}><LiveDetailPage /></Suspense>)} />
              <Route path="machine-types" element={<DefinitionsPage key="machine-types" list="machine-types" />} />
              <Route path="machine-types/:id" element={<DefinitionDetailPage list="machine-types" />} />
              <Route path="products" element={<ProductsPage />} />
              <Route path="product-categories" element={<DefinitionsPage key="product-categories" list="product-categories" />} />
              <Route path="product-categories/:id" element={<DefinitionDetailPage list="product-categories" />} />
              <Route path="users" element={guard('ManageUsers', <UsersPage />)} />
              <Route path="audit" element={guard('ViewAudit', <AuditPage />)} />
              <Route path="account" element={<AccountPage />} />
              <Route path="*" element={<PageHeader title="Sayfa bulunamadı" />} />
            </Route>
          </Routes>
        )
      }}
    </QueryView>
  )
}
