import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Definition, Permission } from '../api/types.ts'
import { Button, Card, ErrorMessage, FormActions, Modal, PageHeader, QueryView, Table, TextField } from '../components/ui.tsx'
import { useDefinitions, type DefinitionList } from '../lib/definitions.ts'
import { formatNumber } from '../lib/format.ts'
import { showServerError } from '../lib/forms.ts'
import { useCan } from '../lib/session.ts'

type Texts = { title: string; one: string; example: string; usage: string; unit: string; usersOf: (id: number) => string; permission: Permission }

const pages: Record<DefinitionList, Texts> = {
  'machine-types': {
    title: 'Makine Tipleri', one: 'Makine tipi', example: 'Lazer kesim', usage: 'Makine sayısı', unit: 'makine',
    usersOf: (id) => `/machines?type=${id}`, permission: 'ManageMachines',
  },
  'product-categories': {
    title: 'Ürün Kategorileri', one: 'Kategori', example: 'Bağlantı elemanı', usage: 'Ürün sayısı', unit: 'ürün',
    usersOf: (id) => `/products?category=${id}`, permission: 'Plan',
  },
}

/** Makine tipleri ve ürün kategorileri aynı ekranı kullanır; yalnızca yazılar ve yetki değişir. */
export default function DefinitionsPage({ list }: { list: DefinitionList }) {
  const texts = pages[list]
  const [editing, setEditing] = useState<Definition | 'new' | null>(null)
  const [deleting, setDeleting] = useState<Definition | null>(null)
  const definitions = useDefinitions(list)
  const canEdit = useCan(texts.permission)

  return (
    <>
      <PageHeader title={texts.title}>
        {canEdit && <Button onClick={() => setEditing('new')}>{texts.one} ekle</Button>}
      </PageHeader>
      <QueryView query={definitions}>
        {(data) => (
          <Card>
            <Table headers={['Ad', texts.usage, ...(canEdit ? ['İşlem'] : [])]} empty={data.length === 0 && 'Henüz kayıt yok.'}>
              {data.map((definition) => (
                <tr key={definition.id}>
                  <td className="font-medium">{definition.name}</td>
                  <td className="tabular-nums">
                    {definition.usageCount > 0 ? (
                      <Link to={texts.usersOf(definition.id)} className="text-blue-700 underline underline-offset-2">
                        {formatNumber(definition.usageCount)} {texts.unit}
                      </Link>
                    ) : <span className="text-slate-500">Kullanılmıyor</span>}
                  </td>
                  {canEdit && (
                    <td>
                      <div className="flex gap-2">
                        <Button variant="secondary" aria-label={`${definition.name}: Düzenle`} onClick={() => setEditing(definition)}>Düzenle</Button>
                        {definition.usageCount === 0 && (
                          <Button variant="secondary" aria-label={`${definition.name}: Sil`} onClick={() => setDeleting(definition)}>Sil</Button>
                        )}
                      </div>
                    </td>
                  )}
                </tr>
              ))}
            </Table>
          </Card>
        )}
      </QueryView>

      {editing && <DefinitionModal list={list} definition={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {deleting && <DeleteModal list={list} definition={deleting} onClose={() => setDeleting(null)} />}
    </>
  )
}

const schema = z.object({ name: z.string().trim().min(1, 'Ad zorunludur.').max(100, 'En fazla 100 karakter olabilir.') })

function DefinitionModal({ list, definition, onClose }: { list: DefinitionList; definition: Definition | null; onClose: () => void }) {
  const texts = pages[list]
  const queryClient = useQueryClient()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: { name: definition?.name ?? '' },
  })
  const { errors } = formState

  const submit = handleSubmit(async (values) => {
    try {
      if (definition) await api.put(`/${list}/${definition.id}`, values)
      else await api.post(`/${list}`, values)
      void queryClient.invalidateQueries()
      onClose()
    } catch (error) {
      showServerError(error, ['name'], setError)
    }
  })

  return (
    <Modal title={definition ? `${texts.one}: düzenle` : `${texts.one} ekle`} onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <TextField label="Ad *" placeholder={texts.example} error={errors.name?.message} {...register('name')}
          hint={definition && definition.usageCount > 0 ? `Ad, bunu kullanan ${formatNumber(definition.usageCount)} ${texts.unit} için de değişir.` : undefined} />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel={definition ? 'Kaydet' : 'Ekle'} onClose={onClose} />
      </form>
    </Modal>
  )
}

function DeleteModal({ list, definition, onClose }: { list: DefinitionList; definition: Definition; onClose: () => void }) {
  const queryClient = useQueryClient()
  const remove = useMutation({
    mutationFn: () => api.delete(`/${list}/${definition.id}`),
    onSuccess: onClose,
    // Bu arada kullanıma alınmış veya silinmişse liste de yenilenir.
    onSettled: () => void queryClient.invalidateQueries(),
  })
  return (
    <Modal title={`${definition.name} silinsin mi?`} onClose={onClose}>
      <p className="text-sm text-slate-600">Hiçbir kayıtta kullanılmıyor. Silinince seçim listelerinden kalkar.</p>
      {remove.error && <div className="mt-3"><ErrorMessage message={remove.error.message} /></div>}
      <div className="mt-4 flex justify-end gap-2">
        <Button variant="secondary" disabled={remove.isPending} onClick={onClose}>Vazgeç</Button>
        <Button variant="danger" disabled={remove.isPending} onClick={() => remove.mutate()}>{remove.isPending ? 'Siliniyor…' : 'Sil'}</Button>
      </div>
    </Modal>
  )
}
