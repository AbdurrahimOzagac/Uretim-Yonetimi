import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { api } from '../api/client.ts'
import type { Paged, Role, User } from '../api/types.ts'
import {
  Button, Card, ColumnInput, ColumnRange, ColumnSelect, ErrorMessage, FormActions, Modal, PageHeader, Pagination, QueryView, SearchInput, Table, TextField,
} from '../components/ui.tsx'
import { filterValue } from '../lib/columnFilters.ts'
import { formatDate, roleLabels } from '../lib/format.ts'
import { passwordField, showServerError } from '../lib/forms.ts'
import { useMe } from '../lib/session.ts'
import { useListParams } from '../lib/useListParams.ts'

const activity = { true: 'Açık', false: 'Kapalı' }
const sorts = ['fullName', 'userName', 'isActive', 'createdAt']
const filterNames = ['search', 'fullName', 'userName', 'role', 'isActive', 'createdFrom', 'createdTo']

const roleHints: Record<Role, string> = {
  Operator: 'İş başlatır, üretim ve arıza girer',
  ShiftLead: 'Üretimi yönetir, düzeltir, makine durdurur',
  Planner: 'Ürün ve iş emri açar, planlar',
  Maintenance: 'Makineleri tanımlar, durdurur, açar',
  Management: 'Raporları ve işlem geçmişini görür',
  Admin: 'Kullanıcıları ve rolleri yönetir',
}

export default function UsersPage() {
  const { page, get, setPage, setFilter, clearFilters, sorting, toggleSort } = useListParams({ sort: 'fullName', desc: false }, sorts)
  const [modal, setModal] = useState<{ kind: 'edit' | 'password'; user: User } | { kind: 'new' } | null>(null)
  const { data: me } = useMe()
  const search = get('search')
  const role = get('role') in roleLabels ? get('role') : ''
  const isActive = get('isActive') in activity ? get('isActive') : ''
  const filters = {
    search, role, isActive, fullName: get('fullName'), userName: get('userName'),
    createdFrom: filterValue('date', get('createdFrom')), createdTo: filterValue('date', get('createdTo')),
  }
  const filtered = Object.values(filters).some(Boolean)
  const params = { page, ...filters, ...sorting }
  const users = useQuery({
    queryKey: ['users', params],
    queryFn: () => api.get<Paged<User>>('/users', params),
    placeholderData: keepPreviousData,
  })

  return (
    <>
      <PageHeader title="Kullanıcılar">
        <Button onClick={() => setModal({ kind: 'new' })}>Kullanıcı ekle</Button>
      </PageHeader>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <SearchInput label="Ad veya kullanıcı adı ara" value={search} onChange={(value) => setFilter('search', value)} />
        {filtered && <Button variant="secondary" onClick={() => clearFilters(filterNames)}>Filtreleri temizle</Button>}
      </div>
      <QueryView query={users}>
        {(data) => (
          <Card>
            <Table
              headers={[
                { label: 'Ad soyad', sort: 'fullName', filter: <ColumnInput label="Ad soyad filtresi" value={filters.fullName} onChange={(value) => setFilter('fullName', value)} /> },
                { label: 'Kullanıcı adı', sort: 'userName', filter: <ColumnInput label="Kullanıcı adı filtresi" value={filters.userName} onChange={(value) => setFilter('userName', value)} /> },
                { label: 'Roller', filter: <ColumnSelect label="Rol filtresi" options={roleLabels} value={role} onChange={(value) => setFilter('role', value)} /> },
                { label: 'Hesap', sort: 'isActive', filter: <ColumnSelect label="Hesap filtresi" options={activity} value={isActive} onChange={(value) => setFilter('isActive', value)} /> },
                { label: 'Açılış', sort: 'createdAt', filter: <ColumnRange label="Açılış" kind="date" name="created" get={get} setFilter={setFilter} /> },
                'İşlem',
              ]}
              sorting={sorting}
              onSort={toggleSort}
              empty={data.items.length === 0 && 'Bu filtrelere uyan kullanıcı yok.'}
            >
              {data.items.map((user) => (
                <tr key={user.id}>
                  <td className="font-medium">{user.fullName}</td>
                  <td>{user.userName}</td>
                  <td>{user.roles.map((name) => roleLabels[name]).join(', ') || <span className="font-medium text-amber-800">Rol yok</span>}</td>
                  <td>{user.isActive ? 'Açık' : <span className="text-red-700">Kapalı</span>}</td>
                  <td className="whitespace-nowrap text-slate-600">{formatDate(user.createdAt)}</td>
                  <td>
                    <div className="flex gap-2">
                      <Button variant="secondary" aria-label={`${user.userName}: Düzenle`} onClick={() => setModal({ kind: 'edit', user })}>Düzenle</Button>
                      {user.id !== me?.id && (
                        <Button variant="secondary" aria-label={`${user.userName}: Şifre ver`} className="whitespace-nowrap" onClick={() => setModal({ kind: 'password', user })}>
                          Şifre ver
                        </Button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </Table>
            <Pagination {...data} onChange={setPage} />
          </Card>
        )}
      </QueryView>
      {modal?.kind === 'new' && <UserModal user={null} isSelf={false} onClose={() => setModal(null)} />}
      {modal?.kind === 'edit' && <UserModal user={modal.user} isSelf={modal.user.id === me?.id} onClose={() => setModal(null)} />}
      {modal?.kind === 'password' && <PasswordModal user={modal.user} onClose={() => setModal(null)} />}
    </>
  )
}

const baseSchema = z.object({
  fullName: z.string().trim().min(1, 'Ad soyad zorunludur.').max(100, 'En fazla 100 karakter olabilir.'),
  userName: z.string(),
  password: z.string(),
  roles: z.array(z.string()),
  isActive: z.boolean(),
})
const newSchema = baseSchema.extend({
  userName: z.string().trim().min(1, 'Kullanıcı adı zorunludur.').max(50, 'En fazla 50 karakter olabilir.')
    .regex(/^[A-Za-z0-9._-]+$/, 'Yalnızca İngilizce harf, rakam, nokta, tire ve alt çizgi kullanın.'),
  password: passwordField,
})

function UserModal({ user, isSelf, onClose }: { user: User | null; isSelf: boolean; onClose: () => void }) {
  const queryClient = useQueryClient()
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(user ? baseSchema : newSchema),
    defaultValues: {
      fullName: user?.fullName ?? '', userName: user?.userName ?? '', password: '', roles: (user?.roles ?? []) as string[], isActive: user?.isActive ?? true,
    },
  })
  const { errors } = formState
  const submit = handleSubmit(async (values) => {
    try {
      // Kendi rolü ve durumu değiştirilemez; kilitli kutular boş gelse de eskisi gönderilir.
      const access = isSelf && user ? { roles: user.roles, isActive: user.isActive } : { roles: values.roles, isActive: values.isActive }
      if (user) await api.put(`/users/${user.id}`, { fullName: values.fullName, ...access })
      else await api.post('/users', values)
      void queryClient.invalidateQueries()
      onClose()
    } catch (error) {
      showServerError(error, ['fullName', 'userName', 'password'], setError)
    }
  })
  return (
    <Modal title={user ? `${user.userName} hesabını düzenle` : 'Kullanıcı ekle'} onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <TextField label="Ad soyad *" error={errors.fullName?.message} {...register('fullName')} />
        {!user && (
          <>
            <TextField label="Kullanıcı adı veya sicil no *" autoCapitalize="none" error={errors.userName?.message} {...register('userName')} />
            <TextField label="Geçici şifre *" type="password" autoComplete="new-password" hint="En az 8 karakter. İlk girişte değiştirmesi istenir." error={errors.password?.message} {...register('password')} />
          </>
        )}
        <fieldset disabled={isSelf}>
          <legend className="mb-1 text-sm font-medium">Roller</legend>
          {Object.entries(roleLabels).map(([value, label]) => (
            <label key={value} className="flex cursor-pointer items-start gap-2 rounded-md px-2 py-1.5 text-sm hover:bg-slate-50">
              <input type="checkbox" value={value} className="mt-0.5 size-4 accent-blue-600" {...register('roles')} />
              <span>
                {label}
                <span className="block text-xs text-slate-500">{roleHints[value as Role]}</span>
              </span>
            </label>
          ))}
          <label className="mt-2 flex cursor-pointer items-center gap-2 border-t border-slate-200 px-2 pt-3 text-sm">
            <input type="checkbox" className="size-4 accent-blue-600" {...register('isActive')} />
            Hesap açık
          </label>
        </fieldset>
        {isSelf && <p className="text-sm text-slate-500">Kendi rollerinizi ve hesap durumunuzu değiştiremezsiniz.</p>}
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel={user ? 'Kaydet' : 'Ekle'} onClose={onClose} />
      </form>
    </Modal>
  )
}

function PasswordModal({ user, onClose }: { user: User; onClose: () => void }) {
  const { register, handleSubmit, setError, formState } = useForm({
    resolver: zodResolver(z.object({ password: passwordField })),
    defaultValues: { password: '' },
  })
  const { errors } = formState
  const submit = handleSubmit(async (values) => {
    try {
      await api.put(`/users/${user.id}/password`, values)
      onClose()
    } catch (error) {
      showServerError(error, ['password'], setError)
    }
  })
  return (
    <Modal title={`${user.fullName} için geçici şifre`} onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <p className="text-sm text-slate-600">Açık oturumları kapanır ve ilk girişte yeni şifre belirlemesi istenir.</p>
        <TextField label="Geçici şifre *" type="password" autoComplete="new-password" hint="En az 8 karakter" error={errors.password?.message} {...register('password')} />
        {errors.root && <ErrorMessage message={errors.root.message!} />}
        <FormActions pending={formState.isSubmitting} submitLabel="Şifreyi ver" onClose={onClose} />
      </form>
    </Modal>
  )
}
