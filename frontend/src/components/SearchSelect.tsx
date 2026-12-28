import { useQuery } from '@tanstack/react-query'
import { useEffect, useId, useState } from 'react'
import { FieldNote } from './ui.tsx'

export type Option = { id: number; label: string; note?: string }

type Props = {
  label: string
  placeholder: string
  value: Option | undefined
  onChange: (value: Option | undefined) => void
  /** Cache anahtarı; her seçim listesi için farklı olmalıdır. */
  source: string
  search: (text: string) => Promise<Option[]>
  error?: string
}

/** Binlerce kayıt arasından seçim: hepsini indirmek yerine yazdıkça sunucuda arar. */
export default function SearchSelect({ label, placeholder, value, onChange, source, search, error }: Props) {
  const id = useId()
  const [text, setText] = useState('')
  const [query, setQuery] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)

  useEffect(() => {
    const timer = setTimeout(() => setQuery(text.trim()), 250)
    return () => clearTimeout(timer)
  }, [text])

  // Ok tuşlarıyla gezerken seçili satır görünür kalsın.
  useEffect(() => {
    if (open) document.getElementById(`${id}-${active}`)?.scrollIntoView({ block: 'nearest' })
  }, [active, open, id])

  const { data, error: loadError } = useQuery({
    queryKey: ['options', source, query],
    queryFn: () => search(query),
    enabled: open,
  })
  // Yazılan metin henüz aranmadıysa eski sonuçlar gösterilmez; yanlış kayıt seçilmesin.
  const options = text.trim() === query ? data : undefined

  function choose(option: Option) {
    onChange(option)
    setText('')
    setOpen(false)
  }

  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-sm font-medium">
        {label}
      </label>
      <div className="relative">
      <input
        id={id}
        role="combobox"
        autoComplete="off"
        aria-expanded={open}
        aria-controls={`${id}-list`}
        aria-activedescendant={open && options?.[active] ? `${id}-${active}` : undefined}
        aria-invalid={error ? true : undefined}
        aria-describedby={`${id}-note`}
        placeholder={placeholder}
        maxLength={200}
        value={open ? text : (value?.label ?? text)}
        onFocus={() => setOpen(true)}
        onClick={() => setOpen(true)}
        onBlur={() => {
          setOpen(false)
          setText('')
        }}
        onChange={(event) => {
          setText(event.target.value)
          setActive(0)
          setOpen(true)
          onChange(undefined)
        }}
        onKeyDown={(event) => {
          const count = options?.length ?? 0
          if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
            event.preventDefault()
            setOpen(true)
            if (count > 0) setActive((active + (event.key === 'ArrowDown' ? 1 : count - 1)) % count)
          } else if (event.key === 'Enter' && open) {
            event.preventDefault()
            if (options?.[active]) choose(options[active])
          } else if (event.key === 'Escape' && open) {
            // İlk Esc yalnızca listeyi kapatır, pencereyi değil.
            event.preventDefault()
            setOpen(false)
          }
        }}
        className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm outline-offset-2 focus:outline-2 focus:outline-blue-600 aria-invalid:border-red-500"
      />
      {open && (
        <ul
          id={`${id}-list`}
          role="listbox"
          aria-label={label}
          // Tıklama, kutunun odağını kaybedip listeyi erken kapatmasın.
          onMouseDown={(event) => event.preventDefault()}
          className="absolute top-full z-10 mt-1 max-h-60 w-full overflow-y-auto rounded-md border border-slate-200 bg-white py-1 text-sm shadow-lg"
        >
          {options?.map((option, index) => (
            <li
              key={option.id}
              id={`${id}-${index}`}
              role="option"
              aria-selected={index === active}
              onMouseEnter={() => setActive(index)}
              onClick={() => choose(option)}
              className={`cursor-pointer px-3 py-2 ${index === active ? 'bg-blue-50' : ''}`}
            >
              {option.label}
              {option.note && <span className="ml-2 text-amber-800">({option.note})</span>}
            </li>
          ))}
          {loadError ? (
            <li className="px-3 py-2 text-red-700">{loadError.message}</li>
          ) : !options ? (
            <li className="px-3 py-2 text-slate-500">Aranıyor…</li>
          ) : (
            options.length === 0 && <li className="px-3 py-2 text-slate-500">Sonuç yok</li>
          )}
        </ul>
      )}
      </div>
      <FieldNote id={`${id}-note`} error={error} />
    </div>
  )
}
