import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Machine, MachineStatus } from '../api/types.ts'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { machineStatusLabels, stopCategoryLabels } from '../lib/format.ts'
import { useLocations } from '../lib/locations.ts'
import { codeField, nameField, optionalCode, optionalDay, optionalId, optionalText, showServerError } from '../lib/forms.ts'
import { ErrorMessage, FormActions, Modal, QueryView, SelectField, TextAreaField, TextField } from './ui.tsx'

const machineSchema = z.object({
  code: codeField,
  name: nameField,
  typeId: optionalId,
  location: optionalText(100),
  model: optionalText(200),
  serialNumber: optionalText(100),
  nextMaintenanceDate: optionalDay,
  deviceId: optionalCode,
})

type MachineModalProps = { machine: Machine | null; onClose: () => void }

export function MachineModal(props: MachineModalProps) {
  const types = useDefinitions('machine-types')
  return (
    <Modal title={props.machine ? 'Makineyi düzenle' : 'Makine ekle'} onClose={props.onClose}>
      {/* Form, liste gelmeden açılmaz; yoksa kayıtlı tip seçili görünmez ve kaydedince silinirdi. */}
      <QueryView query={types}>{(data) => <MachineForm {...props} types={toOptions(data, { id: props.machine?.typeId, name: props.machine?.type })} />}</QueryView>
    </Modal>
  )
}

function MachineForm({ machine, types, onClose }: MachineModalProps & { types: Map<string, string> }) {
  const queryClient = useQueryClient()
  const locations = useLocations()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(machineSchema),
    defaultValues: {
      code: machine?.code ?? '',
      name: machine?.name ?? '',
      typeId: String(machine?.typeId ?? ''),
      location: machine?.location ?? '',
      model: machine?.model ?? '',
      serialNumber: machine?.serialNumber ?? '',
      nextMaintenanceDate: machine?.nextMaintenanceDate ?? '',
      deviceId: machine?.deviceId ?? '',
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
      showServerError(error, ['code', 'name', 'typeId', 'location', 'model', 'serialNumber', 'nextMaintenanceDate', 'deviceId'], setError)
    }
  })

  return (
      <form onSubmit={submit} noValidate className="space-y-3">
        <div className="grid gap-3 sm:grid-cols-2">
          <TextField label="Kod *" placeholder="PRES-01" error={errors.code?.message} {...register('code')} />
          <SelectField label="Tip" options={types} placeholder="Seçilmedi" error={errors.typeId?.message} {...register('typeId')} />
        </div>
        <TextField label="Ad *" placeholder="Hidrolik pres" error={errors.name?.message} {...register('name')} />
        <div className="grid gap-3 sm:grid-cols-2">
          <TextField label="Konum" placeholder="Hat 1" list="locations" error={errors.location?.message} {...register('location')} />
          {/* Var olan konumlar önerilir; aynı yer iki farklı yazılmasın. */}
          <datalist id="locations">{locations.data?.map((location) => <option key={location} value={location} />)}</datalist>
          <TextField label="Marka / model" error={errors.model?.message} {...register('model')} />
          <TextField label="Seri no" error={errors.serialNumber?.message} {...register('serialNumber')} />
          <TextField label="Sonraki bakım" type="date" error={errors.nextMaintenanceDate?.message} {...register('nextMaintenanceDate')} />
        </div>
        <TextField label="IoT cihaz no" placeholder="D-0001" hint="Makineye takılı cihazın üzerinde yazar. Cihaz yoksa boş bırakın." error={errors.deviceId?.message} {...register('deviceId')} />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel={machine ? 'Kaydet' : 'Ekle'} onClose={onClose} />
      </form>
  )
}

const statusSchema = z
  .object({ status: z.string(), category: z.string().transform((value) => value || null), reason: optionalText(500) })
  .refine(({ status, category }) => status === 'Active' || category, { path: ['category'], message: 'Makinenin neden durduğunu seçin.' })
  .refine(({ category, reason }) => category !== 'Other' || reason, { path: ['reason'], message: 'Nedeni kısaca yazın.' })

export function MachineStatusModal({ machine, onClose }: { machine: Machine; onClose: () => void }) {
  const queryClient = useQueryClient()
  // Duran makinenin durumu aynı kalıp yalnızca nedeni değişebilir.
  const options = machine.status === 'Active'
    ? { Maintenance: machineStatusLabels.Maintenance, Passive: machineStatusLabels.Passive }
    : { ...machineStatusLabels, [machine.status]: `${machineStatusLabels[machine.status]} (nedeni değişecek)` }
  const { register, control, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(statusSchema),
    defaultValues: { status: machine.status === 'Active' ? 'Maintenance' : ('Active' satisfies MachineStatus), category: '', reason: '' },
  })
  const [status, category] = useWatch({ control, name: ['status', 'category'] })
  const stopping = status !== 'Active'
  const { errors } = formState

  const submit = handleSubmit(async (values) => {
    try {
      await api.put(`/machines/${machine.id}/status`, stopping ? values : { ...values, category: null })
      onClose()
    } catch (error) {
      showServerError(error, ['category', 'reason'], setError)
    }
    void queryClient.invalidateQueries()
  })

  return (
    <Modal title={`${machine.code} durumunu değiştir`} onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <SelectField label="Yeni durum" options={options} {...register('status')} />
        {stopping && (
          <SelectField label="Neden *" placeholder="Seçin" options={stopCategoryLabels} error={errors.category?.message} {...register('category')} />
        )}
        <TextAreaField
          label={category === 'Other' && stopping ? 'Açıklama *' : 'Açıklama'}
          placeholder={stopping ? 'Örnek: hidrolik yağ kaçağı' : 'Örnek: conta değişti'}
          error={errors.reason?.message}
          {...register('reason')}
        />
        {stopping && machine.runningWorkOrderId && (
          <p className="rounded-md bg-amber-50 px-3 py-2 text-sm text-amber-950">
            Bu makinede #{machine.runningWorkOrderId} numaralı iş çalışıyor. Makineyi durdurursanız iş duraklatılır.
          </p>
        )}
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel="Kaydet" onClose={onClose} />
      </form>
    </Modal>
  )
}
