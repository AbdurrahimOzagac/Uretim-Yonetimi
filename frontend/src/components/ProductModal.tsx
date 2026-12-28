import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Product } from '../api/types.ts'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { productActivityLabels, productUnitLabels } from '../lib/format.ts'
import { codeField, nameField, optionalId, optionalText, showServerError } from '../lib/forms.ts'
import { ErrorMessage, FormActions, Modal, QueryView, SelectField, TextAreaField, TextField } from './ui.tsx'

const schema = z.object({
  stockCode: codeField,
  name: nameField,
  categoryId: optionalId,
  unit: z.string(),
  description: optionalText(1000),
  unitProductionSeconds: z
    .string()
    .trim()
    .min(1, 'Süre zorunludur.')
    .regex(/^\d+([.,]\d{1,2})?$/, 'En fazla iki ondalıklı bir sayı girin (örnek: 12,5).')
    .transform((value) => Number(value.replace(',', '.')))
    .refine((value) => value > 0 && value <= 99_999_999.99, "0'dan büyük ve en fazla 99.999.999,99 olmalıdır."),
  isActive: z.string().transform((value) => value === 'true'),
})

type ProductModalProps = { product: Product | null; onClose: () => void }

export default function ProductModal(props: ProductModalProps) {
  const categories = useDefinitions('product-categories')
  return (
    <Modal title={props.product ? 'Ürünü düzenle' : 'Ürün ekle'} onClose={props.onClose}>
      {/* Form, liste gelmeden açılmaz; yoksa kayıtlı kategori seçili görünmez ve kaydedince silinirdi. */}
      <QueryView query={categories}>{(data) => <ProductForm {...props} categories={toOptions(data, { id: props.product?.categoryId, name: props.product?.category })} />}</QueryView>
    </Modal>
  )
}

function ProductForm({ product, categories, onClose }: ProductModalProps & { categories: Map<string, string> }) {
  const queryClient = useQueryClient()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: {
      stockCode: product?.stockCode ?? '',
      name: product?.name ?? '',
      categoryId: String(product?.categoryId ?? ''),
      unit: product?.unit ?? 'Piece',
      description: product?.description ?? '',
      unitProductionSeconds: product ? String(product.unitProductionSeconds).replace('.', ',') : '',
      isActive: String(product?.isActive ?? true),
    },
  })
  const { errors } = formState

  const submit = handleSubmit(async (values) => {
    try {
      if (product) await api.put(`/products/${product.id}`, values)
      else await api.post('/products', values)
      void queryClient.invalidateQueries()
      onClose()
    } catch (error) {
      showServerError(error, ['stockCode', 'name', 'categoryId', 'description', 'unitProductionSeconds'], setError)
    }
  })

  return (
      <form onSubmit={submit} noValidate className="space-y-3">
        <div className="grid gap-3 sm:grid-cols-2">
          <TextField label="Stok kodu *" placeholder="STK-001" error={errors.stockCode?.message} {...register('stockCode')} />
          <SelectField label="Kategori" options={categories} placeholder="Seçilmedi" error={errors.categoryId?.message} {...register('categoryId')} />
        </div>
        <TextField label="Ad *" placeholder="M8 vida" error={errors.name?.message} {...register('name')} />
        <div className="grid gap-3 sm:grid-cols-2">
          <TextField
            label="Birim üretim süresi (sn) *"
            inputMode="decimal"
            placeholder="12,5"
            error={errors.unitProductionSeconds?.message}
            {...register('unitProductionSeconds')}
          />
          <SelectField label="Birim" options={productUnitLabels} {...register('unit')} />
        </div>
        <TextAreaField label="Açıklama" rows={2} error={errors.description?.message} {...register('description')} />
        <SelectField label="Durum" options={productActivityLabels} hint="Pasif ürüne yeni iş emri açılamaz; eski işler etkilenmez." {...register('isActive')} />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel={product ? 'Kaydet' : 'Ekle'} onClose={onClose} />
      </form>
  )
}
