import { Route, Routes } from 'react-router'
import Layout from './components/Layout.tsx'
import PlaceholderPage from './pages/PlaceholderPage.tsx'

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<PlaceholderPage title="Dashboard" />} />
        <Route path="work-orders" element={<PlaceholderPage title="İş Emirleri" />} />
        <Route path="machines" element={<PlaceholderPage title="Makineler" />} />
        <Route path="products" element={<PlaceholderPage title="Ürünler" />} />
        <Route path="*" element={<PlaceholderPage title="Sayfa bulunamadı" message="Bu adreste bir sayfa yok." />} />
      </Route>
    </Routes>
  )
}
