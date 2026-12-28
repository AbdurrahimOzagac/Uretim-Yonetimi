import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { Link, useLocation, useParams } from 'react-router'
import { z } from 'zod'
import { ApiError, api } from '../api/client.ts'
import type { Paged, ProductionRecord, WorkOrder } from '../api/types.ts'
import {
  Button, Card, DateWarning, ErrorMessage, Facts, FormActions, Modal, PageHeader, Pagination, Priority, Progress, QueryView, SelectField,
  StatusBadge, Table, TextAreaField, TextField,
} from '../components/ui.tsx'
import {
  formatDate, formatDuration, formatNumber, formatRate, priorityLabels, productUnitLabels, scrapReasonLabels,
} from '../lib/format.ts'
import { optionalDay, optionalQuantity, optionalText, showServerError } from '../lib/forms.ts'
import { newUuid } from '../lib/uuid.ts'

export default function WorkOrderDetailPage() {
  const { id = '' } = useParams()
  const order = useQuery({
    queryKey: ['work-orders', id],
    queryFn: () => api.get<WorkOrder>(`/work-orders/${encodeURIComponent(id)}`),
    // Başka birinin girdiği üretim de görünsün; biten işte yenilemeye gerek yok.
    refetchInterval: (query) => (query.state.data?.status === 'InProgress' ? 10_000 : false),
  })

  return (
    <>
      <Link to="/work-orders" className="mb-4 inline-block text-sm text-blue-700 underline underline-offset-2">
        ← İş emirleri
      </Link>
      <QueryView query={order}>{(data) => <Detail key={data.id} order={data} now={order.dataUpdatedAt} />}</QueryView>
    </>
  )
}

function Detail({ order, now }: { order: WorkOrder; now: number }) {
  const queryClient = useQueryClient()
  const [modal, setModal] = useState<'cancel' | 'plan' | null>(null)
  const action = useMutation({
    mutationFn: (name: 'start' | 'cancel') => api.post(`/work-orders/${order.id}/${name}`),
    // Hata olsa da yenilenir: durum başka bir kullanıcı tarafından değişmiş olabilir.
    onSettled: () => {
      setModal(null)
      return queryClient.invalidateQueries()
    },
  })

  const open = order.status === 'Pending' || order.status === 'InProgress'
  const unit = productUnitLabels[order.productUnit]
  const remaining = order.targetQuantity - order.producedQuantity
  const end = order.completedAt ?? order.cancelledAt
  const facts: Record<string, ReactNode> = {
    Makine: (
      <Link to={`/machines/${order.machineId}`} className="text-blue-700 underline underline-offset-2">
        {order.machineCode} · {order.machineName}
      </Link>
    ),
    Ürün: `${order.productStockCode} · ${order.productName}`,
    Öncelik: <Priority value={order.priority} />,
    Termin: <DateWarning date={order.dueDate} warning={order.isOverdue && 'Gecikti'} />,
    Fire: `${formatNumber(order.scrapQuantity)} ${unit} (${formatRate(order.scrapQuantity, order.producedQuantity + order.scrapQuantity)})`,
    'Planlanan süre': formatDuration(order.targetQuantity * order.unitProductionSeconds),
    ...(order.startedAt && {
      'Geçen süre': formatDuration(((end ? Date.parse(end) : now) - Date.parse(order.startedAt)) / 1000),
    }),
    ...(open && { Kalan: `${formatNumber(remaining)} ${unit}, yaklaşık ${formatDuration(remaining * order.unitProductionSeconds)}` }),
    Oluşturulma: formatDate(order.createdAt),
    Başlama: formatDate(order.startedAt),
    ...(order.completedAt && { Tamamlanma: formatDate(order.completedAt) }),
    ...(order.cancelledAt && { İptal: formatDate(order.cancelledAt) }),
  }

  return (
    <>
      <PageHeader title={`İş emri #${order.id}`}>
        <div className="flex flex-wrap items-center gap-3">
          <StatusBadge status={order.status} />
          {order.status === 'Pending' && (
            <Button disabled={action.isPending} onClick={() => action.mutate('start')}>Başlat</Button>
          )}
          {open && <Button variant="secondary" onClick={() => setModal('plan')}>Planı düzenle</Button>}
          {open && (
            <Button variant="secondary" disabled={action.isPending} onClick={() => setModal('cancel')}>İptal et</Button>
          )}
        </div>
      </PageHeader>

      {action.error && <div className="mb-4"><ErrorMessage message={action.error.message} /></div>}
      {order.note && (
        <p className="mb-6 rounded-md bg-amber-50 px-4 py-3 text-sm whitespace-pre-line text-amber-950">
          <strong>Not:</strong> {order.note}
        </p>
      )}

      <div className="grid gap-6 lg:grid-cols-3">
        {/* Dar ekranda üretim formu bilgilerin üstünde durur: sahada en çok o kullanılır. */}
        <Card className="p-5 lg:order-last">
          <h2 className="mb-3 font-semibold">Üretim gir</h2>
          {order.status === 'InProgress' ? (
            <ProductionForm order={order} />
          ) : (
            <p className="text-sm text-slate-600">
              {order.status === 'Pending' ? 'Üretim girmek için önce iş emrini başlatın.' : 'Bu iş emri kapandı, üretim girilemez.'}
            </p>
          )}
        </Card>
        <Card className="p-5 lg:col-span-2">
          <div className="mb-5"><Progress produced={order.producedQuantity} target={order.targetQuantity} /></div>
          <Facts items={facts} />
        </Card>
      </div>

      <ProductionRecords order={order} />

      {modal === 'plan' && <PlanModal order={order} onClose={() => setModal(null)} />}
      {modal === 'cancel' && (
        <ConfirmModal
          title="İş emri iptal edilsin mi?"
          text="Bu işlem geri alınamaz. Girilmiş üretim kayıtları silinmez."
          confirmLabel="İş emrini iptal et"
          pending={action.isPending}
          onConfirm={() => action.mutate('cancel')}
          onClose={() => setModal(null)}
        />
      )}
    </>
  )
}

function ConfirmModal(props: {
  title: string
  text: string
  confirmLabel: string
  pending: boolean
  onConfirm: () => void
  onClose: () => void
}) {
  return (
    <Modal title={props.title} onClose={props.onClose}>
      <p className="text-sm text-slate-600">{props.text}</p>
      <div className="mt-5 flex justify-end gap-2">
        <Button variant="secondary" disabled={props.pending} onClick={props.onClose}>Vazgeç</Button>
        <Button variant="danger" disabled={props.pending} onClick={props.onConfirm}>
          {props.pending ? 'Bekleyin…' : props.confirmLabel}
        </Button>
      </div>
    </Modal>
  )
}

const planSchema = z.object({ priority: z.string(), dueDate: optionalDay, note: optionalText(1000) })

function PlanModal({ order, onClose }: { order: WorkOrder; onClose: () => void }) {
  const queryClient = useQueryClient()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(planSchema),
    defaultValues: { priority: order.priority, dueDate: order.dueDate ?? '', note: order.note ?? '' },
  })
  const { errors } = formState
  const submit = handleSubmit(async (values) => {
    try {
      await api.put(`/work-orders/${order.id}`, values)
      onClose()
    } catch (error) {
      showServerError(error, ['dueDate', 'note'], setError)
    }
    void queryClient.invalidateQueries()
  })
  return (
    <Modal title="Planı düzenle" onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <SelectField label="Öncelik" options={priorityLabels} {...register('priority')} />
        <TextField label="Termin" type="date" error={errors.dueDate?.message} {...register('dueDate')} />
        <TextAreaField label="Not" error={errors.note?.message} {...register('note')} />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel="Kaydet" onClose={onClose} />
      </form>
    </Modal>
  )
}

const productionSchema = z
  .object({
    quantity: optionalQuantity,
    scrapQuantity: optionalQuantity,
    scrapReason: z.string().transform((value) => value || null),
    operatorName: optionalText(100),
  })
  .refine((v) => v.quantity > 0 || v.scrapQuantity > 0, { path: ['quantity'], message: 'Sağlam veya fire miktarı girin.' })
  .refine((v) => v.scrapQuantity === 0 || v.scrapReason, { path: ['scrapReason'], message: 'Fire nedenini seçin.' })

const operatorKey = 'operatorName'

function ProductionForm({ order }: { order: WorkOrder }) {
  const queryClient = useQueryClient()
  const { state } = useLocation()
  const [saved, setSaved] = useState('')
  // Bağlantı koparsa kaydın yapılıp yapılmadığını bilemeyiz. Aynı miktarlar aynı numarayla
  // tekrar gönderilir; sunucu ilkini kaydettiyse ikinci kez saymaz.
  const [attempt, setAttempt] = useState<{ key: string; requestId: string } | null>(null)
  const { register, control, handleSubmit, setError, reset, formState } = useForm({
    resolver: zodResolver(productionSchema),
    // Aynı tabletten aynı kişi girer; adını her seferinde yazmasın.
    defaultValues: { quantity: '', scrapQuantity: '', scrapReason: '', operatorName: localStorage.getItem(operatorKey) ?? '' },
  })
  const { errors } = formState
  const [quantity, scrap] = useWatch({ control, name: ['quantity', 'scrapQuantity'] })
  const unit = productUnitLabels[order.productUnit]
  const remaining = order.targetQuantity - order.producedQuantity

  const submit = handleSubmit(async (values) => {
    setSaved('')
    const key = `${values.quantity}/${values.scrapQuantity}`
    const current = attempt?.key === key ? attempt : { key, requestId: newUuid() }
    setAttempt(current)
    try {
      await api.post(`/work-orders/${order.id}/production-records`, { ...values, requestId: current.requestId })
      setAttempt(null)
      localStorage.setItem(operatorKey, values.operatorName)
      reset({ quantity: '', scrapQuantity: '', scrapReason: '', operatorName: values.operatorName })
      setSaved(`Kaydedildi: ${formatNumber(values.quantity)} sağlam, ${formatNumber(values.scrapQuantity)} fire.`)
    } catch (error) {
      // Sunucu isteği açıkça reddettiyse sonuç bellidir; sıradaki deneme yeni bir giriştir.
      if (error instanceof ApiError && error.status >= 400 && error.status < 500) setAttempt(null)
      showServerError(error, ['quantity', 'scrapQuantity', 'scrapReason', 'operatorName'], setError)
    }
    void queryClient.invalidateQueries()
  })

  return (
    <form onSubmit={submit} noValidate className="space-y-3">
      <TextField
        label={`Sağlam (${unit})`}
        inputMode="numeric"
        autoFocus={state?.enterProduction === true}
        hint={`En fazla ${formatNumber(remaining)}`}
        error={errors.quantity?.message}
        {...register('quantity')}
      />
      <TextField label={`Fire (${unit})`} inputMode="numeric" placeholder="0" error={errors.scrapQuantity?.message} {...register('scrapQuantity')} />
      {Number(scrap) > 0 && (
        <SelectField label="Fire nedeni *" placeholder="Seçin" options={scrapReasonLabels} error={errors.scrapReason?.message} {...register('scrapReason')} />
      )}
      <TextField label="Operatör" placeholder="Ad soyad" error={errors.operatorName?.message} {...register('operatorName')} />
      {errors.root && <ErrorMessage message={errors.root.message!} />}
      <Button type="submit" disabled={formState.isSubmitting} className="w-full">
        {formState.isSubmitting ? 'Kaydediliyor…' : Number(quantity) === remaining ? 'Kaydet ve işi tamamla' : 'Kaydet'}
      </Button>
      <p role="status" className="text-sm text-emerald-800">{saved}</p>
      <p className="text-xs text-slate-500">
        Sağlam üretim {formatNumber(order.targetQuantity)} olunca iş otomatik tamamlanır. Fire hedefe sayılmaz.
      </p>
    </form>
  )
}

function ProductionRecords({ order }: { order: WorkOrder }) {
  const queryClient = useQueryClient()
  const [page, setPage] = useState(1)
  const [voiding, setVoiding] = useState<ProductionRecord | null>(null)
  const records = useQuery({
    queryKey: ['work-orders', String(order.id), 'records', page],
    queryFn: () => api.get<Paged<ProductionRecord>>(`/work-orders/${order.id}/production-records`, { page, pageSize: 10 }),
    placeholderData: keepPreviousData,
  })
  const undo = useMutation({
    mutationFn: (record: ProductionRecord) => api.post(`/work-orders/${order.id}/production-records/${record.id}/void`),
    onSettled: () => {
      setVoiding(null)
      return queryClient.invalidateQueries()
    },
  })
  const canUndo = order.status === 'InProgress'

  return (
    <section className="mt-8">
      <h2 className="mb-3 text-lg font-semibold">Üretim kayıtları</h2>
      {undo.error && <div className="mb-4"><ErrorMessage message={undo.error.message} /></div>}
      <QueryView query={records}>
        {(data) => (
          <Card>
            <Table
              headers={['Tarih', 'Sağlam', 'Fire', 'Fire nedeni', 'Operatör', ...(canUndo ? ['İşlem'] : [])]}
              empty={data.items.length === 0 && 'Henüz üretim girilmedi.'}
            >
              {data.items.map((record) => (
                <tr key={record.id} className={record.voidedAt ? 'text-slate-400 [&_.amount]:line-through' : ''}>
                  <td className="whitespace-nowrap">
                    {formatDate(record.recordedAt)}
                    {record.voidedAt && <div className="text-xs text-slate-600">Geri alındı: {formatDate(record.voidedAt)}</div>}
                  </td>
                  <td className="amount tabular-nums">{formatNumber(record.quantity)}</td>
                  <td className="amount tabular-nums">{formatNumber(record.scrapQuantity)}</td>
                  <td>{record.scrapReason ? scrapReasonLabels[record.scrapReason] : '—'}</td>
                  <td>{record.operatorName ?? '—'}</td>
                  {canUndo && (
                    <td>
                      {!record.voidedAt && (
                        <Button variant="secondary" className="whitespace-nowrap" onClick={() => setVoiding(record)}>Geri al</Button>
                      )}
                    </td>
                  )}
                </tr>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
      {voiding && (
        <ConfirmModal
          title="Üretim girişi geri alınsın mı?"
          text={`${formatNumber(voiding.quantity)} sağlam ve ${formatNumber(voiding.scrapQuantity)} fire toplamdan düşülür. Kayıt "geri alındı" olarak listede kalır.`}
          confirmLabel="Geri al"
          pending={undo.isPending}
          onConfirm={() => undo.mutate(voiding)}
          onClose={() => setVoiding(null)}
        />
      )}
    </section>
  )
}
