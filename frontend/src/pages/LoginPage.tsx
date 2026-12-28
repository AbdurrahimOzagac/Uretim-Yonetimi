import { useQueryClient } from '@tanstack/react-query'
import { type ReactNode, useState } from 'react'
import { api } from '../api/client.ts'
import { Brand } from '../components/Layout.tsx'
import PasswordForm from '../components/PasswordForm.tsx'
import { Button, ErrorMessage, TextField } from '../components/ui.tsx'
import { useLogout } from '../lib/session.ts'

/** Giriş, ilk şifre ve rol bekleme ekranlarının ortak görünümü. */
function Welcome({ title, text, children }: { title: string; text: string; children: ReactNode }) {
  return (
    <div className="grid min-h-dvh lg:grid-cols-2">
      <div className="relative hidden flex-col justify-between overflow-hidden bg-slate-900 p-12 text-slate-300 lg:flex">
        <div aria-hidden="true" className="absolute -top-40 -right-40 size-[36rem] rounded-full bg-blue-600/25 blur-3xl" />
        <div aria-hidden="true" className="absolute -bottom-52 -left-32 size-[30rem] rounded-full bg-cyan-500/15 blur-3xl" />
        <Brand className="relative" />
        <div className="relative max-w-md">
          <p className="text-4xl leading-tight font-semibold tracking-tight text-white">Atölyenin tamamı tek ekranda.</p>
          <ul className="mt-8 space-y-3 text-sm">
            <li>Hangi makinede ne üretiliyor, anında görün.</li>
            <li>Hedef, fire ve duruş aynı yerde.</li>
            <li>Her işlemi kimin, ne zaman yaptığı kayıtlı.</li>
          </ul>
        </div>
        <span />
      </div>
      <div className="flex items-center justify-center bg-white px-6 py-12">
        <div className="w-full max-w-sm">
          <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
          <p className="mt-1 mb-8 text-sm text-slate-600">{text}</p>
          {children}
        </div>
      </div>
    </div>
  )
}

export default function LoginPage() {
  const queryClient = useQueryClient()
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')

  const submit = async (form: FormData) => {
    setPending(true)
    setError('')
    try {
      await api.post('/auth/login', { userName: form.get('userName'), password: form.get('password') })
      // Adres değişmediği için kullanıcı, oturumu kapanmadan önceki sayfasına döner.
      await queryClient.invalidateQueries({ queryKey: ['me'] })
    } catch (reason) {
      setError((reason as Error).message)
    }
    setPending(false)
  }

  return (
    <Welcome title="Giriş yapın" text="Kullanıcı adınızı veya sicil numaranızı girin.">
      <form
        className="space-y-4"
        onSubmit={(event) => {
          event.preventDefault()
          void submit(new FormData(event.currentTarget))
        }}
      >
        <TextField label="Kullanıcı adı" name="userName" autoComplete="username" autoCapitalize="none" required maxLength={50} autoFocus />
        <TextField label="Şifre" name="password" type="password" autoComplete="current-password" required maxLength={128} />
        {error && <ErrorMessage message={error} />}
        <Button type="submit" disabled={pending} className="w-full py-2.5">{pending ? 'Giriş yapılıyor…' : 'Giriş yap'}</Button>
      </form>
    </Welcome>
  )
}

export const FirstPasswordPage = () => (
  <Welcome title="Yeni şifrenizi belirleyin" text="Şu anki şifrenizi yöneticiniz verdi. Devam etmek için kendinize ait bir şifre seçin.">
    <PasswordForm />
  </Welcome>
)

export function NoRolePage() {
  const queryClient = useQueryClient()
  const logout = useLogout()
  return (
    <Welcome title="Rolünüz henüz tanımlanmadı" text="Hesabınız açık ama hiçbir yetkiniz yok. Sistem yöneticinizden rol isteyin.">
      <div className="flex gap-2">
        <Button onClick={() => queryClient.invalidateQueries({ queryKey: ['me'] })}>Yeniden kontrol et</Button>
        <Button variant="secondary" disabled={logout.isPending} onClick={() => logout.mutate()}>Çıkış</Button>
      </div>
    </Welcome>
  )
}
