import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Machine, MachineStatus, MachineType } from '../api/types.ts'
import { machineStatusLabels, machineTypeLabels } from '../lib/format.ts'
import { codeField, nameField, optionalDay, optionalText, showServerError } from '../lib/forms.ts'
import { ErrorMessage, FormActions, Modal, SelectField, TextAreaField, TextField } from './ui.tsx'

const machineSchema = z.object({
  code: codeField,
  name: nameField,
  type: z.string(),
  location: optionalText(100),
  model: optionalText(200),
  serialNumber: optionalText(100),
  nextMaintenanceDate: optionalDay,
})

export function MachineModal({ machine, onClose }: { machine: Machine | null; onClose: () => void }) {
  const queryClient = useQueryClient()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(machineSchema),
    defaultValues: {
      code: machine?.code ?? '',
      name: machine?.name ?? '',
      type: machine?.type ?? ('Other' satisfies MachineType),
      location: machine?.location ?? '',
      model: machine?.model ?? '',
      serialNumber: machine?.serialNumber ?? '',
      nextMaintenanceDate: machine?.nextMaintenanceDate ?? '',
    },
  })
  const { errors } = formState

  const submit = handleSubmit(async (values) => {
    try {
      if (machine) await api.put(`/machines/${machine.id}`, values)
      else await api.post('/machines', values)
      void queryClient.invalidateQueries()
      onClose()
    } catch (error) {
      showServerError(error, ['code', 'name', 'location', 'model', 'serialNumber', 'nextMaintenanceDate'], setError)
    }
  })

  return (
    <Modal title={machine ? 'Makineyi düzenle' : 'Makine ekle'} onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <div className="grid gap-3 sm:grid-cols-2">
          <TextField label="Kod *" placeholder="PRES-01" error={errors.code?.message} {...register('code')} />
          <SelectField label="Tip" options={machineTypeLabels} {...register('type')} />
        </div>
        <TextField label="Ad *" placeholder="Hidrolik pres" error={errors.name?.message} {...register('name')} />
        <div className="grid gap-3 sm:grid-cols-2">
          <TextField label="Konum" placeholder="Hat 1" error={errors.location?.message} {...register('location')} />
          <TextField label="Marka / model" error={errors.model?.message} {...register('model')} />
          <TextField label="Seri no" error={errors.serialNumber?.message} {...register('serialNumber')} />
          <TextField label="Sonraki bakım" type="date" error={errors.nextMaintenanceDate?.message} {...register('nextMaintenanceDate')} />
        </div>
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel={machine ? 'Kaydet' : 'Ekle'} onClose={onClose} />
      </form>
    </Modal>
  )
}

const statusSchema = z
  .object({ status: z.string(), reason: optionalText(500) })
  .refine(({ status, reason }) => status === 'Active' || reason, { path: ['reason'], message: 'Makinenin neden durduğunu yazın.' })

export function MachineStatusModal({ machine, onClose }: { machine: Machine; onClose: () => void }) {
  const queryClient = useQueryClient()
  // Yalnızca geçilebilecek durumlar gösterilir.
  const options = Object.fromEntries(Object.entries(machineStatusLabels).filter(([status]) => status !== machine.status))
  const { register, control, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(statusSchema),
    defaultValues: { status: machine.status === 'Active' ? 'Maintenance' : ('Active' satisfies MachineStatus), reason: '' },
  })
  const stopping = useWatch({ control, name: 'status' }) !== 'Active'
  const { errors } = formState

  const submit = handleSubmit(async (values) => {
    try {
      await api.put(`/machines/${machine.id}/status`, values)
      onClose()
    } catch (error) {
      showServerError(error, ['reason'], setError)
    }
    void queryClient.invalidateQueries()
  })

  return (
    <Modal title={`${machine.code} durumunu değiştir`} onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <SelectField label="Yeni durum" options={options} {...register('status')} />
        <TextAreaField
          label={stopping ? 'Neden *' : 'Açıklama'}
          placeholder={stopping ? 'Örnek: hidrolik yağ kaçağı' : 'Örnek: conta değişti'}
          error={errors.reason?.message}
          {...register('reason')}
        />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel="Kaydet" onClose={onClose} />
      </form>
    </Modal>
  )
}
