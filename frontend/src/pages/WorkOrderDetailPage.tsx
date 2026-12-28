import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useLocation, useParams } from 'react-router'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Paged, ProductionRecord, WorkOrder } from '../api/types.ts'
import {
  Button, Card, ErrorMessage, Modal, PageHeader, Pagination, Progress, QueryView, StatusBadge, Table, TextField,
} from '../components/ui.tsx'
import { formatDate, formatDuration, formatNumber } from '../lib/format.ts'
import { quantityField, showServerError } from '../lib/forms.ts'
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
      <QueryView query={order}>{(data) => <Detail key={data.id} order={data} />}</QueryView>
    </>
  )
}

function Detail({ order }: { order: WorkOrder }) {
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)
  const action = useMutation({
    mutationFn: (name: 'start' | 'cancel') => api.post(`/work-orders/${order.id}/${name}`),
    // Hata olsa da yenilenir: durum başka bir kullanıcı tarafından değişmiş olabilir.
    onSettled: () => {
      setConfirming(false)
      return queryClient.invalidateQueries()
    },
  })

  const open = order.status === 'Pending' || order.status === 'InProgress'
  const remaining = order.targetQuantity - order.producedQuantity
  const facts: [string, string][] = [
    ['Makine', `${order.machineCode} · ${order.machineName}`],
    ['Ürün', `${order.productStockCode} · ${order.productName}`],
    ['Birim üretim süresi', `${formatNumber(order.unitProductionSeconds)} sn`],
    ['Oluşturulma', formatDate(order.createdAt)],
    ['Başlama', formatDate(order.startedAt)],
    order.status === 'Cancelled'
      ? ['İptal', formatDate(order.cancelledAt)]
      : ['Tamamlanma', formatDate(order.completedAt)],
  ]
  if (open) facts.push(['Kalan miktar', `${formatNumber(remaining)} adet`])
  if (open) facts.push(['Kalan tahmini süre', formatDuration(remaining * order.unitProductionSeconds)])

  return (
    <>
      <PageHeader title={`İş emri #${order.id}`}>
        <div className="flex items-center gap-3">
          <StatusBadge status={order.status} />
          {order.status === 'Pending' && (
            <Button disabled={action.isPending} onClick={() => action.mutate('start')}>Başlat</Button>
          )}
          {open && (
            <Button variant="secondary" disabled={action.isPending} onClick={() => setConfirming(true)}>İptal et</Button>
          )}
        </div>
      </PageHeader>

      {action.error && <div className="mb-4"><ErrorMessage message={action.error.message} /></div>}

      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="p-5 lg:col-span-2">
          <Progress produced={order.producedQuantity} target={order.targetQuantity} />
          <dl className="mt-5 grid gap-4 text-sm sm:grid-cols-2">
            {facts.map(([label, value]) => (
              <div key={label}>
                <dt className="text-slate-500">{label}</dt>
                <dd className="font-medium">{value}</dd>
              </div>
            ))}
          </dl>
        </Card>
        <Card className="p-5">
          <h2 className="mb-3 font-semibold">Üretim gir</h2>
          {order.status === 'InProgress' ? (
            <ProductionForm order={order} />
          ) : (
            <p className="text-sm text-slate-600">
              {order.status === 'Pending' ? 'Üretim girmek için önce iş emrini başlatın.' : 'Bu iş emri kapandı, üretim girilemez.'}
            </p>
          )}
        </Card>
      </div>

      <ProductionRecords orderId={order.id} />

      {confirming && (
        <Modal title="İş emri iptal edilsin mi?" onClose={() => setConfirming(false)}>
          <p className="text-sm text-slate-600">Bu işlem geri alınamaz. Girilmiş üretim kayıtları silinmez.</p>
          <div className="mt-5 flex justify-end gap-2">
            <Button variant="secondary" disabled={action.isPending} onClick={() => setConfirming(false)}>Vazgeç</Button>
            <Button variant="danger" disabled={action.isPending} onClick={() => action.mutate('cancel')}>
              {action.isPending ? 'İptal ediliyor…' : 'İş emrini iptal et'}
            </Button>
          </div>
        </Modal>
      )}
    </>
  )
}

const schema = z.object({ quantity: quantityField })

function ProductionForm({ order }: { order: WorkOrder }) {
  const queryClient = useQueryClient()
  const { state } = useLocation()
  const [saved, setSaved] = useState<number | null>(null)
  // Bağlantı koparsa kaydın yapılıp yapılmadığını bilemeyiz. Aynı miktar aynı numarayla
  // tekrar gönderilir; sunucu ilkini kaydettiyse ikinci kez saymaz.
  const [attempt, setAttempt] = useState<{ quantity: number; requestId: string } | null>(null)
  const { register, handleSubmit, setError, reset, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: { quantity: '' },
  })
  const { errors } = formState

  const submit = handleSubmit(async ({ quantity }) => {
    setSaved(null)
    const current = attempt?.quantity === quantity ? attempt : { quantity, requestId: newUuid() }
    setAttempt(current)
    try {
      await api.post(`/work-orders/${order.id}/production-records`, current)
      setAttempt(null)
      reset()
      setSaved(quantity)
    } catch (error) {
      showServerError(error, ['quantity'], setError)
    }
    void queryClient.invalidateQueries()
  })

  return (
    <form onSubmit={submit} noValidate className="space-y-3">
      <TextField
        label="Miktar (adet)"
        inputMode="numeric"
        autoFocus={state?.enterProduction === true}
        hint={`En fazla ${formatNumber(order.targetQuantity - order.producedQuantity)} adet`}
        error={errors.quantity?.message}
        {...register('quantity')}
      />
      {errors.root && <ErrorMessage message={errors.root.message!} />}
      <Button type="submit" disabled={formState.isSubmitting} className="w-full">
        {formState.isSubmitting ? 'Kaydediliyor…' : 'Kaydet'}
      </Button>
      <p role="status" className="text-sm text-emerald-800">
        {saved !== null && `${formatNumber(saved)} adet kaydedildi.`}
      </p>
    </form>
  )
}

function ProductionRecords({ orderId }: { orderId: number }) {
  const [page, setPage] = useState(1)
  const records = useQuery({
    queryKey: ['work-orders', String(orderId), 'records', page],
    queryFn: () => api.get<Paged<ProductionRecord>>(`/work-orders/${orderId}/production-records`, { page, pageSize: 10 }),
    placeholderData: keepPreviousData,
  })
  return (
    <section className="mt-8">
      <h2 className="mb-3 text-lg font-semibold">Üretim kayıtları</h2>
      <QueryView query={records}>
        {(data) => (
          <Card>
            <Table headers={['Tarih', 'Miktar']} empty={data.items.length === 0 && 'Henüz üretim girilmedi.'}>
              {data.items.map((record) => (
                <tr key={record.id}>
                  <td>{formatDate(record.recordedAt)}</td>
                  <td className="tabular-nums">{formatNumber(record.quantity)} adet</td>
                </tr>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
    </section>
  )
}
