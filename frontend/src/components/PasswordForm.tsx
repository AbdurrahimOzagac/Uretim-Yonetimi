import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { api } from '../api/client.ts'
import { passwordField, showServerError } from '../lib/forms.ts'
import { Button, ErrorMessage, TextField } from './ui.tsx'

const schema = z
  .object({ currentPassword: z.string().min(1, 'Mevcut şifre zorunludur.'), newPassword: passwordField, repeat: z.string() })
  .refine((v) => v.newPassword === v.repeat, { path: ['repeat'], message: 'Şifreler aynı değil.' })

export default function PasswordForm() {
  const queryClient = useQueryClient()
  const [saved, setSaved] = useState(false)
  const { register, handleSubmit, setError, reset, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: { currentPassword: '', newPassword: '', repeat: '' },
  })
  const { errors } = formState
  const submit = handleSubmit(async ({ currentPassword, newPassword }) => {
    setSaved(false)
    try {
      await api.put('/auth/password', { currentPassword, newPassword })
      reset()
      setSaved(true)
      void queryClient.invalidateQueries({ queryKey: ['me'] })
    } catch (error) {
      showServerError(error, ['currentPassword', 'newPassword'], setError)
    }
  })
  return (
    <form onSubmit={submit} noValidate className="space-y-3">
      <TextField label="Mevcut şifre" type="password" autoComplete="current-password" error={errors.currentPassword?.message} {...register('currentPassword')} />
      <TextField label="Yeni şifre" type="password" autoComplete="new-password" hint="En az 8 karakter" error={errors.newPassword?.message} {...register('newPassword')} />
      <TextField label="Yeni şifre (tekrar)" type="password" autoComplete="new-password" error={errors.repeat?.message} {...register('repeat')} />
      {errors.root && <ErrorMessage message={errors.root.message!} />}
      <Button type="submit" disabled={formState.isSubmitting}>{formState.isSubmitting ? 'Kaydediliyor…' : 'Şifreyi değiştir'}</Button>
      <p role="status" className="text-sm text-emerald-800">{saved && 'Şifreniz değişti.'}</p>
    </form>
  )
}
