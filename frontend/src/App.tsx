import { lazy, Suspense } from 'react'
import { Route, Routes } from 'react-router'
import Layout from './components/Layout.tsx'
import { PageHeader } from './components/ui.tsx'
import MachineDetailPage from './pages/MachineDetailPage.tsx'
import MachinesPage from './pages/MachinesPage.tsx'
import ProductsPage from './pages/ProductsPage.tsx'
import WorkOrderDetailPage from './pages/WorkOrderDetailPage.tsx'
import WorkOrdersPage from './pages/WorkOrdersPage.tsx'

// Grafik kütüphanesi büyük olduğu için yalnızca dashboard açılınca indirilir.
const DashboardPage = lazy(() => import('./pages/DashboardPage.tsx'))

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Suspense fallback={<p className="text-slate-500">Yükleniyor…</p>}><DashboardPage /></Suspense>} />
        <Route path="work-orders" element={<WorkOrdersPage />} />
        <Route path="work-orders/:id" element={<WorkOrderDetailPage />} />
        <Route path="machines" element={<MachinesPage />} />
        <Route path="machines/:id" element={<MachineDetailPage />} />
        <Route path="products" element={<ProductsPage />} />
        <Route path="*" element={<PageHeader title="Sayfa bulunamadı" />} />
      </Route>
    </Routes>
  )
}
