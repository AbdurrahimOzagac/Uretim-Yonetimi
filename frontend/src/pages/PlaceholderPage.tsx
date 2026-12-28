type Props = { title: string; message?: string }

export default function PlaceholderPage({ title, message = 'Bu ekran sonraki adımlarda eklenecek.' }: Props) {
  return (
    <>
      <h1 className="text-2xl font-semibold">{title}</h1>
      <p className="mt-2 text-slate-600">{message}</p>
    </>
  )
}
