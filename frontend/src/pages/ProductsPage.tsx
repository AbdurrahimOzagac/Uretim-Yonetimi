import { useState } from 'react'
import ProductList from '../components/ProductList.tsx'
import ProductModal from '../components/ProductModal.tsx'
import { Button, PageHeader } from '../components/ui.tsx'
import { useCan } from '../lib/session.ts'

export default function ProductsPage() {
  const [adding, setAdding] = useState(false)
  const canPlan = useCan('Plan')
  return (
    <>
      <PageHeader title="Ürünler">
        {canPlan && <Button onClick={() => setAdding(true)}>Ürün ekle</Button>}
      </PageHeader>
      <ProductList />
      {adding && <ProductModal product={null} onClose={() => setAdding(false)} />}
    </>
  )
}
