import { useEffect, useId, useRef, useState, type ComponentProps, type ReactNode } from 'react'
import type { MachineStatus, WorkOrderPriority, WorkOrderStatus } from '../api/types.ts'
import { formatDay, formatNumber, machineStatusLabels, percent, priorityLabels, workOrderStatusLabels } from '../lib/format.ts'
import { filterRules } from '../lib/columnFilters.ts'
import type { SortState } from '../lib/useListParams.ts'

const inputClass =
  'w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm outline-offset-2 focus:outline-2 focus:outline-blue-600 aria-invalid:border-red-500 disabled:bg-slate-100'

const buttonStyles = {
  primary: 'bg-blue-600 text-white hover:bg-blue-700',
  secondary: 'border border-slate-300 bg-white text-slate-700 hover:bg-slate-50',
  danger: 'bg-red-600 text-white hover:bg-red-700',
}

export function Button({
  variant = 'primary',
  className = '',
  ...props
}: ComponentProps<'button'> & { variant?: keyof typeof buttonStyles }) {
  return (
    <button
      type="button"
      {...props}
      className={`cursor-pointer rounded-md px-3 py-2 text-sm font-medium outline-offset-2 focus-visible:outline-2 focus-visible:outline-blue-600 disabled:cursor-not-allowed disabled:opacity-50 ${buttonStyles[variant]} ${className}`}
    />
  )
}

export function PageHeader({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
      <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
      {children}
    </div>
  )
}

export function Card({ className = '', ...props }: ComponentProps<'section'>) {
  return <section {...props} className={`rounded-xl border border-slate-200/80 bg-white shadow-xs ${className}`} />
}

type FieldProps = { label: string; error?: string; hint?: string }

export function TextField({ label, error, hint, ...props }: FieldProps & ComponentProps<'input'>) {
  const id = useId()
  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-sm font-medium">
        {label}
      </label>
      <input
        id={id}
        autoComplete="off"
        {...props}
        className={inputClass}
        aria-invalid={error ? true : undefined}
        aria-describedby={`${id}-note`}
      />
      <FieldNote id={`${id}-note`} error={error} hint={hint} />
    </div>
  )
}

export function SelectField({
  label,
  error,
  hint,
  options,
  placeholder,
  ...props
}: FieldProps & ComponentProps<'select'> & { options: Record<string, string> | Map<string, string>; placeholder?: string }) {
  const id = useId()
  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-sm font-medium">
        {label}
      </label>
      <select id={id} {...props} className={inputClass} aria-invalid={error ? true : undefined} aria-describedby={`${id}-note`}>
        {placeholder && <option value="">{placeholder}</option>}
        {[...(options instanceof Map ? options : Object.entries(options))].map(([value, text]) => (
          <option key={value} value={value}>
            {text}
          </option>
        ))}
      </select>
      <FieldNote id={`${id}-note`} error={error} hint={hint} />
    </div>
  )
}

export function TextAreaField({ label, error, hint, ...props }: FieldProps & ComponentProps<'textarea'>) {
  const id = useId()
  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-sm font-medium">
        {label}
      </label>
      <textarea id={id} rows={3} {...props} className={inputClass} aria-invalid={error ? true : undefined} aria-describedby={`${id}-note`} />
      <FieldNote id={`${id}-note`} error={error} hint={hint} />
    </div>
  )
}

/** Liste üstündeki açılır filtre. */
export function FilterSelect({
  label,
  all,
  options,
  value,
  onChange,
  className = 'max-w-full rounded-md border border-slate-300 bg-white px-2 py-2 text-sm',
}: {
  label: string
  all: string
  options: Record<string, string> | Map<string, string>
  value: string
  onChange: (value: string) => void
  className?: string
}) {
  return (
    <select
      aria-label={label}
      value={value}
      onChange={(event) => onChange(event.target.value)}
      className={className}
    >
      <option value="">{all}</option>
      {[...(options instanceof Map ? options : Object.entries(options))].map(([key, text]) => (
        <option key={key} value={key}>
          {text}
        </option>
      ))}
    </select>
  )
}

/** Az sayıda seçenekten birini seçen bitişik düğmeler. */
export function Segmented({ label, options, value, onChange }: {
  label: string
  options: Record<string, string>
  value: string
  onChange: (value: string) => void
}) {
  return (
    <div role="group" aria-label={label} className="inline-flex flex-wrap rounded-lg bg-slate-200/70 p-1 text-sm font-medium">
      {Object.entries(options).map(([key, text]) => (
        <button key={key} type="button" aria-pressed={key === value} onClick={() => onChange(key)}
          className={`cursor-pointer rounded-md px-3 py-1.5 focus-visible:outline-2 focus-visible:outline-blue-600 ${key === value ? 'bg-white text-slate-900 shadow-sm' : 'text-slate-600 hover:text-slate-900'}`}>
          {text}
        </button>
      ))}
    </div>
  )
}

export function FilterCheckbox({ label, checked, onChange }: { label: string; checked: boolean; onChange: (checked: boolean) => void }) {
  return (
    <label className="flex cursor-pointer items-center gap-2 text-sm">
      <input type="checkbox" className="size-4 accent-blue-600" checked={checked} onChange={(event) => onChange(event.target.checked)} />
      {label}
    </label>
  )
}

/** Etiket ve değerlerden oluşan bilgi listesi. */
export function Facts({ items }: { items: Record<string, ReactNode> }) {
  return (
    <dl className="grid grid-cols-2 gap-4 text-sm">
      {Object.entries(items).map(([label, value]) => (
        <div key={label}>
          <dt className="text-slate-500">{label}</dt>
          <dd className="font-medium break-words">{value || '—'}</dd>
        </div>
      ))}
    </dl>
  )
}

export function FieldNote({ id, error, hint }: { id: string; error?: string; hint?: string }) {
  return (
    <p id={id} className={`mt-1 text-sm ${error ? 'text-red-700' : 'text-slate-500'}`}>
      {error ?? hint}
    </p>
  )
}

export function ErrorMessage({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-md bg-red-50 px-4 py-3 text-sm text-red-800">
      {message}
      {onRetry && (
        <Button variant="secondary" onClick={onRetry}>
          Tekrar dene
        </Button>
      )}
    </div>
  )
}

type QueryLike<T> = { data: T | undefined; error: Error | null; refetch: () => unknown }

/** Her ekranda aynı davranış: yükleniyor, hata veya içerik. Eski veri varken gelen hata içeriği silmez. */
export function QueryView<T>({ query, children }: { query: QueryLike<T>; children: (data: T) => ReactNode }) {
  return (
    <>
      {query.error && (
        <div className="mb-4">
          <ErrorMessage message={query.error.message} onRetry={() => query.refetch()} />
        </div>
      )}
      {query.data !== undefined
        ? children(query.data)
        : !query.error && (
            <p role="status" className="animate-pulse py-10 text-center text-sm text-slate-500">
              Yükleniyor…
            </p>
          )}
    </>
  )
}

function SortableHeader({
  label,
  direction,
  onClick,
}: {
  label: string
  direction?: 'ascending' | 'descending'
  onClick: () => void
}) {
  const arrow = (active: boolean) => (active ? 'stroke-blue-600' : 'stroke-slate-300 group-hover:stroke-slate-400')
  return (
    <th scope="col" aria-sort={direction} className="px-2 py-1.5 font-medium whitespace-nowrap">
      <button
        type="button"
        onClick={onClick}
        className={`group flex cursor-pointer items-center gap-1.5 rounded px-2 py-1.5 hover:bg-slate-100 focus-visible:outline-2 focus-visible:outline-blue-600 ${direction ? 'text-slate-900' : ''}`}
      >
        {label}
        <svg aria-hidden="true" viewBox="0 0 10 14" className="h-3.5 w-2.5 fill-none stroke-2" strokeLinecap="round" strokeLinejoin="round">
          <path d="M2 5l3-3 3 3" className={arrow(direction === 'ascending')} />
          <path d="M2 9l3 3 3-3" className={arrow(direction === 'descending')} />
        </svg>
      </button>
    </th>
  )
}

/** filter: başlığın altında duran, o sütuna ait filtre. */
export type Header = string | { label: string; sort?: string; filter?: ReactNode }

type TableProps = {
  headers: Header[]
  empty?: string | false
  sorting?: SortState
  onSort?: (sort: string) => void
  children: ReactNode
}

export function Table({ headers, empty, sorting, onSort, children }: TableProps) {
  const columns = headers.map((header) => (typeof header === 'string' ? { label: header, sort: undefined, filter: undefined } : header))
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-sm">
        <thead className="border-b border-slate-200 text-slate-500">
          <tr>
            {columns.map(({ label, sort }) =>
              sort ? (
                <SortableHeader
                  key={label}
                  label={label}
                  direction={sorting?.sort === sort ? (sorting.desc ? 'descending' : 'ascending') : undefined}
                  onClick={() => onSort?.(sort)}
                />
              ) : (
                <th key={label} scope="col" className="px-4 py-3 font-medium whitespace-nowrap">
                  {label}
                </th>
              ),
            )}
          </tr>
          {columns.some((column) => column.filter) && (
            <tr>
              {columns.map(({ label, filter }) => <td key={label} className="px-2 pb-2 align-top first:pl-4">{filter}</td>)}
            </tr>
          )}
        </thead>
        <tbody className="divide-y divide-slate-100 [&_td]:px-4 [&_td]:py-3">{children}</tbody>
      </table>
      {empty && <p className="px-4 py-10 text-center text-sm text-slate-500">{empty}</p>}
    </div>
  )
}

export function Pagination({
  page,
  pageSize,
  totalCount,
  hasMore,
  onChange,
}: {
  page: number
  pageSize: number
  totalCount: number
  /** Sunucu yalnızca ilk 10.000 kaydı sayar ve gezdirir. */
  hasMore: boolean
  onChange: (page: number) => void
}) {
  const lastPage = Math.max(1, Math.ceil(totalCount / pageSize))
  if (totalCount === 0) return null
  return (
    <nav aria-label="Sayfalar" className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 px-4 py-3 text-sm text-slate-600">
      <span>
        {formatNumber(totalCount)}{hasMore && '+'} kayıt · Sayfa {formatNumber(page)} / {formatNumber(lastPage)}
        {hasMore && page >= lastPage && <strong className="ml-2 font-medium text-amber-900">Devamı için arama veya filtre kullanın.</strong>}
      </span>
      <span className="flex gap-2">
        <Button variant="secondary" disabled={page <= 1} onClick={() => onChange(1)}>
          İlk
        </Button>
        <Button variant="secondary" disabled={page <= 1} onClick={() => onChange(Math.min(page - 1, lastPage))}>
          Önceki
        </Button>
        <Button variant="secondary" disabled={page >= lastPage} onClick={() => onChange(page + 1)}>
          Sonraki
        </Button>
        <Button variant="secondary" disabled={page >= lastPage} onClick={() => onChange(lastPage)}>
          Son
        </Button>
      </span>
    </nav>
  )
}

/** Yazma durunca (300 ms) bildirir; her tuşta sunucuya istek gitmez. accepts'e uymayan yarım değer beklenir. */
function useTyped(value: string, onChange: (value: string) => void, accepts: (value: string) => boolean = () => true) {
  const [text, setText] = useState(value)
  const [sent, setSent] = useState(value)
  const [previousValue, setPreviousValue] = useState(value)

  // Değer dışarıdan değiştiyse (menü, geri tuşu) kutu da güncellenir; kendi gönderdiğimizse dokunulmaz.
  if (value !== previousValue) {
    setPreviousValue(value)
    if (value !== sent) {
      setText(value)
      setSent(value)
    }
  }

  const search = text.trim()
  const valid = search === '' || accepts(search)
  useEffect(() => {
    if (search === sent || !valid) return
    const timer = setTimeout(() => {
      setSent(search)
      onChange(search)
    }, 300)
    return () => clearTimeout(timer)
  })
  return { text, setText, valid }
}

export function SearchInput({ value, onChange, label }: { value: string; onChange: (value: string) => void; label: string }) {
  const { text, setText } = useTyped(value, onChange)
  return (
    <input
      type="search"
      aria-label={label}
      placeholder={label}
      maxLength={200}
      value={text}
      onChange={(event) => setText(event.target.value)}
      className={`${inputClass} sm:max-w-xs`}
    />
  )
}

const columnFilterClass =
  'w-full rounded-md border border-slate-300 bg-white px-2 py-1 text-sm font-normal text-slate-900 outline-offset-1 focus:outline-2 focus:outline-blue-600 aria-invalid:border-red-500'

const columnFilterKinds = {
  text: { type: 'search', width: 'min-w-20' },
  date: { type: 'date', width: 'min-w-28 text-xs!' },
  number: { type: 'text', width: 'min-w-20' },
}

/** Sütun başlığının altındaki yazılan filtre. */
export function ColumnInput({ label, kind = 'text', placeholder = 'ara', value, onChange }: {
  label: string
  kind?: keyof typeof columnFilterKinds
  placeholder?: string
  value: string
  onChange: (value: string) => void
}) {
  const { type, width } = columnFilterKinds[kind]
  const { text, setText, valid } = useTyped(value, onChange, filterRules[kind])
  return (
    <input type={type} aria-label={label} title={label} placeholder={placeholder} maxLength={200} value={text} aria-invalid={!valid || undefined}
      // Yarım bırakılan tarih veya sayı filtreye yansımadığı için kutuda da kalmaz.
      onBlur={() => !valid && setText(value)}
      inputMode={kind === 'number' ? 'decimal' : undefined} onChange={(event) => setText(event.target.value)} className={`${columnFilterClass} ${width}`} />
  )
}

/** Sütun başlığının altındaki seçilen filtre. */
export function ColumnSelect(props: Omit<ComponentProps<typeof FilterSelect>, 'all' | 'className'> & { all?: string }) {
  return <FilterSelect all="Tümü" className={`${columnFilterClass} min-w-24`} {...props} />
}

const ends = { date: ['ilk gün', 'son gün'], number: ['en az', 'en çok'] }

/** Bir sütunda iki bilgi varsa iki filtre üst üste durur. */
export const ColumnFilters = ({ children }: { children: ReactNode }) => <div className="space-y-1">{children}</div>

/** İki uçlu filtre: en az ve en çok ya da ilk ve son gün. */
export function ColumnRange({ label, kind, name, get, setFilter }: {
  label: string
  kind: 'date' | 'number'
  name: string
  get: (name: string) => string
  setFilter: (name: string, value: string) => void
}) {
  return (
    <div className="space-y-1">
      {(['From', 'To'] as const).map((end, index) => (
        <ColumnInput key={end} kind={kind} label={`${label}: ${ends[kind][index]}`}
          placeholder={ends[kind][index]} value={get(name + end)} onChange={(value) => setFilter(name + end, value)} />
      ))}
    </div>
  )
}

export function Modal({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  useEffect(() => {
    const dialog = ref.current!
    dialog.showModal()
    return () => dialog.close()
  }, [])

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      onCancel={(event) => {
        event.preventDefault()
        onClose()
      }}
      className="m-auto w-[calc(100%-2rem)] max-w-md overflow-y-auto rounded-lg p-6 shadow-xl backdrop:bg-slate-900/40"
    >
      <h2 id={titleId} className="mb-4 text-lg font-semibold">
        {title}
      </h2>
      {children}
    </dialog>
  )
}

export function FormActions({ pending, submitLabel, onClose }: { pending: boolean; submitLabel: string; onClose: () => void }) {
  return (
    <div className="flex justify-end gap-2 pt-2">
      <Button variant="secondary" onClick={onClose} disabled={pending}>
        Vazgeç
      </Button>
      <Button type="submit" disabled={pending}>
        {pending ? 'Kaydediliyor…' : submitLabel}
      </Button>
    </div>
  )
}

const statusColors = {
  Active: 'bg-emerald-100 text-emerald-800',
  Passive: 'bg-slate-200 text-slate-700',
  Maintenance: 'bg-amber-100 text-amber-900',
  Pending: 'bg-slate-200 text-slate-700',
  InProgress: 'bg-blue-100 text-blue-800',
  Completed: 'bg-emerald-100 text-emerald-800',
  Cancelled: 'bg-red-100 text-red-800',
}

export function StatusBadge({ status, paused }: { status: MachineStatus | WorkOrderStatus; paused?: boolean }) {
  const label = paused ? 'Duraklatıldı' : { ...machineStatusLabels, ...workOrderStatusLabels }[status]
  return (
    <span className={`inline-block rounded-full px-2.5 py-0.5 text-xs font-medium whitespace-nowrap ${paused ? statusColors.Maintenance : statusColors[status]}`}>
      {label}
    </span>
  )
}

const priorityColors: Record<WorkOrderPriority, string> = {
  Urgent: 'text-red-700 font-semibold',
  High: 'text-amber-800 font-semibold',
  Normal: 'text-slate-700',
  Low: 'text-slate-500',
}

export function Priority({ value }: { value: WorkOrderPriority }) {
  return <span className={`whitespace-nowrap ${priorityColors[value]}`}>{priorityLabels[value]}</span>
}

/** Tarih; süresi geçmişse yanında nedeniyle birlikte kırmızı görünür. */
export function DateWarning({ date, warning }: { date: string | null; warning?: string | false }) {
  return (
    <span className={`whitespace-nowrap ${warning ? 'font-semibold text-red-700' : ''}`}>
      {formatDay(date)}
      {warning && <span className="block text-xs">{warning}</span>}
    </span>
  )
}

export function Progress({ produced, target }: { produced: number; target: number }) {
  const value = percent(produced, target)
  return (
    <div className="min-w-32">
      <div
        role="progressbar"
        aria-label="İlerleme"
        aria-valuenow={value}
        aria-valuemin={0}
        aria-valuemax={100}
        className="h-2 overflow-hidden rounded-full bg-slate-200"
      >
        <div className="h-full rounded-full bg-blue-600" style={{ width: `${value}%` }} />
      </div>
      <div className="mt-1 text-xs whitespace-nowrap text-slate-600 tabular-nums">
        {formatNumber(produced)} / {formatNumber(target)} (%{value})
      </div>
    </div>
  )
}
