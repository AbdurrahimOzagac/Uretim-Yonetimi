import { useState } from 'react'
import MachineList from '../components/MachineList.tsx'
import { MachineModal } from '../components/MachineModals.tsx'
import { Button, PageHeader } from '../components/ui.tsx'
import { useCan } from '../lib/session.ts'

export default function MachinesPage() {
  const [adding, setAdding] = useState(false)
  const canManage = useCan('ManageMachines')
  return (
    <>
      <PageHeader title="Makineler">
        {canManage && <Button onClick={() => setAdding(true)}>Makine ekle</Button>}
      </PageHeader>
      <MachineList />
      {adding && <MachineModal machine={null} onClose={() => setAdding(false)} />}
    </>
  )
}
