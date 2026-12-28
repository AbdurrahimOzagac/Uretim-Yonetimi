import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import { api } from '../api/client.ts'
import type { Metrics, OperatorReport, Report, ShiftOption } from '../api/types.ts'
import { Kpi, OeeCard, OeeChart, ProductionChart, ProductionKpis, ScrapReasons, StopReasons } from '../components/charts.tsx'
import LinkRow from '../components/LinkRow.tsx'
import SearchSelect from '../components/SearchSelect.tsx'
import { Button, Card, ErrorMessage, FilterSelect, PageHeader, QueryView, SearchInput, Segmented, Table } from '../components/ui.tsx'
import { filterValue } from '../lib/columnFilters.ts'
import { toOptions, useDefinitions } from '../lib/definitions.ts'
import { dayFromToday, formatDate, formatDay, formatDuration, formatHours, formatNumber, formatPercent, formatRate } from '../lib/format.ts'
import { locationOptions, useLocations } from '../lib/locations.ts'
import { searchMachines } from '../lib/options.ts'
import type { ReportInfo } from '../lib/reportExcel.ts'
import { useCan } from '../lib/session.ts'
import { sortRows, useLocalSort } from '../lib/sorting.ts'
import type { SortState } from '../lib/useListParams.ts'

const presets: Record<string, string> = { '-6': 'Son 7 gün', '-27': 'Son 4 hafta', '-90': 'Son 13 hafta', '-364': 'Son 1 yıl' }

export default function ReportsPage() {
  const [search, setSearch] = useSearchParams()
  const canCompare = useCan('CompareOperators')
  const tabs = { production: 'Üretim ve fire', oee: 'OEE', stops: 'Duruşlar', ...(canCompare && { operators: 'Operatörler' }) }
  const tab = (search.get('tab') ?? '') in tabs ? search.get('tab')! : 'production'
  const range = { from: search.get('from') ?? dayFromToday(-27), to: search.get('to') ?? dayFromToday() }
  const params = {
    ...range, shift: search.get('shift') || undefined, machineId: search.get('machineId') || undefined,
    typeId: filterValue('id', search.get('typeId') ?? '') || undefined, location: search.get('location') || undefined,
  }
  const set = (values: Record<string, string>) =>
    setSearch((current) => {
      for (const [name, value] of Object.entries(values)) {
        if (value) current.set(name, value)
        else current.delete(name)
      }
      return current
    }, { replace: true })

  const shifts = useQuery({ queryKey: ['shifts'], queryFn: () => api.get<ShiftOption[]>('/reports/shifts'), staleTime: Infinity })
  const report = useQuery({
    queryKey: ['reports', params],
    queryFn: () => api.get<Report>('/reports', params),
    placeholderData: keepPreviousData,
    enabled: tab !== 'operators',
  })
  const operators = useQuery({
    queryKey: ['reports', 'operators', params],
    queryFn: () => api.get<OperatorReport[]>('/reports/operators', params),
    placeholderData: keepPreviousData,
    enabled: tab === 'operators',
  })
  const [machineLabel, setMachineLabel] = useState('')
  const machine = params.machineId
    ? { id: Number(params.machineId), label: machineLabel || report.data?.machines.filter((m) => String(m.id) === params.machineId).map((m) => `${m.code} · ${m.name}`)[0] || `Makine #${params.machineId}` }
    : undefined
  const preset = range.to === dayFromToday() ? (Object.keys(presets).find((offset) => dayFromToday(Number(offset)) === range.from) ?? '') : ''

  const types = useDefinitions('machine-types')
  const locations = useLocations()
  const shift = shifts.data?.find((s) => String(s.no) === params.shift)
  const info: ReportInfo = [
    ['Dönem', `${formatDay(range.from)} – ${formatDay(range.to)}`],
    ['Vardiya', shift?.name ?? (params.shift ? `${params.shift}. vardiya` : 'Tüm vardiyalar')],
    ['Makine', machine?.label ?? 'Tüm makineler'],
    ...(params.typeId ? [['Makine tipi', toOptions(types.data).get(params.typeId) ?? `#${params.typeId}`] as [string, string]] : []),
    ...(params.location ? [['Konum', params.location] as [string, string]] : []),
  ]
  const fileName = `${tab === 'operators' ? 'operator-raporu' : 'uretim-raporu'}_${range.from}_${range.to}`
  // Filtre değişince yenisi gelene kadar eski rapor görünür; o sırada alınan dosyanın başlığı içeriğiyle uyuşmazdı.
  const shown = tab === 'operators' ? operators : report
  const ready = shown.isSuccess && !shown.isPlaceholderData && !shown.isError
  const excel = useMutation({
    mutationFn: async () => {
      // Excel kütüphanesi yalnızca düğmeye basınca indirilir.
      const { saveOperators, saveReport } = await import('../lib/reportExcel.ts')
      if (tab === 'operators') await saveOperators(operators.data!, info, fileName)
      else await saveReport(report.data!, info, fileName)
    },
  })
  const print = () => {
    // Tarayıcı, PDF dosyasına sayfanın başlığını ad olarak verir.
    const title = document.title
    document.title = fileName
    window.print()
    document.title = title
  }

  const dateClass = 'rounded-md border border-slate-300 bg-white px-2 py-2 text-sm'

  return (
    <>
      <PageHeader title="Raporlar">
        <div className="flex flex-wrap items-center gap-2 print:hidden">
          <Segmented label="Rapor" options={tabs} value={tab} onChange={(value) => set({ tab: value })} />
          <Button variant="secondary" disabled={!ready || excel.isPending} onClick={() => excel.mutate()}>{excel.isPending ? 'Hazırlanıyor…' : 'Excel’e aktar'}</Button>
          <Button variant="secondary" disabled={!ready} onClick={print}>PDF / Yazdır</Button>
        </div>
      </PageHeader>

      {excel.error && <div className="mb-4 print:hidden"><ErrorMessage message="Excel dosyası hazırlanamadı. Sayfayı yenileyip tekrar deneyin." /></div>}
      <div className="mb-4 hidden text-sm print:block">
        <p className="text-base font-semibold">{tabs[tab as keyof typeof tabs]}</p>
        <p>{info.map(([label, value]) => `${label}: ${value}`).join(' · ')}</p>
        <p className="text-slate-600">Alındığı zaman: {formatDate(new Date(shown.dataUpdatedAt).toISOString())}</p>
      </div>
      <Card className="mb-4 flex flex-wrap items-end gap-3 p-4 print:hidden">
        <Segmented label="Dönem" options={presets} value={preset} onChange={(offset) => set({ from: dayFromToday(Number(offset)), to: dayFromToday() })} />
        <span className="flex items-center gap-2">
          <input type="date" aria-label="Başlangıç" className={dateClass} value={range.from} onChange={(e) => set({ from: e.target.value })} />
          –
          <input type="date" aria-label="Bitiş" className={dateClass} value={range.to} onChange={(e) => set({ to: e.target.value })} />
        </span>
        {shifts.data && (
          <FilterSelect label="Vardiya filtresi" all="Tüm vardiyalar" value={params.shift ?? ''} onChange={(value) => set({ shift: value })}
            options={Object.fromEntries(shifts.data.map((shift) => [shift.no, `${shift.name} (${shift.start.slice(0, 5)}–${shift.end.slice(0, 5)})`]))} />
        )}
        <FilterSelect label="Makine tipi filtresi" all="Tüm tipler" options={toOptions(types.data)} value={params.typeId ?? ''} onChange={(value) => set({ typeId: value })} />
        <FilterSelect label="Konum filtresi" all="Tüm konumlar" options={locationOptions(locations.data)} value={params.location ?? ''} onChange={(value) => set({ location: value })} />
        <div className="w-64 [&_label]:sr-only [&_p]:hidden">
          <SearchSelect label="Makine filtresi" placeholder="Tüm makineler" source="machines" search={searchMachines} value={machine}
            onChange={(option) => { setMachineLabel(option?.label ?? ''); set({ machineId: option ? String(option.id) : '' }) }} />
        </div>
        {machine && <Button variant="secondary" onClick={() => set({ machineId: '' })}>Tüm makineler</Button>}
      </Card>

      {tab === 'operators' ? (
        <QueryView query={operators}>{(data) => <Operators rows={data} />}</QueryView>
      ) : (
        <QueryView query={report}>
          {(data) => (
            <div className="space-y-4">
              {data.to >= dayFromToday() && (
                <p className="text-sm text-slate-600">Bugün henüz bitmediği için önceki dönemle karşılaştırma eksik olabilir. Kesin sonuç için bitişi dün seçin.</p>
              )}
              {tab === 'production' && <Production data={data} />}
              {tab === 'oee' && <Oee data={data} />}
              {tab === 'stops' && <Stops data={data} />}
            </div>
          )}
        </QueryView>
      )}
    </>
  )
}

const Heading = ({ children }: { children: ReactNode }) => <h2 className="px-5 pt-5 pb-2 font-semibold">{children}</h2>

function Production({ data }: { data: Report }) {
  return (
    <>
      <div className="grid gap-4 md:grid-cols-3 print:grid-cols-3"><ProductionKpis total={data.total} previous={data.previous} /></div>
      <ProductionChart days={data.days} />
      <div className="grid gap-4 xl:grid-cols-2 print:grid-cols-2">
        <Card>
          <Heading>Vardiyalar</Heading>
          <Table headers={['Vardiya', 'Sağlam', 'Fire', 'Fire oranı']}>
            {data.shifts.map(({ shift, name, metrics }) => <OutputRow key={shift} name={name} {...metrics} />)}
          </Table>
        </Card>
        <ScrapReasons rows={data.scrapReasons} />
      </div>
      <Card>
        <Heading>En çok üretilen ürünler</Heading>
        <Table headers={['Ürün', 'Sağlam', 'Fire', 'Fire oranı']} empty={data.products.length === 0 && 'Bu tarihlerde üretim yok.'}>
          {data.products.map((product) => <OutputRow key={product.id} {...product} name={`${product.stockCode} · ${product.name}`} />)}
        </Table>
      </Card>
      <MachineTable data={data} title="Makineler" columns={[
        { label: 'Sağlam', value: (m) => m.quantity }, { label: 'Fire', value: (m) => m.scrapQuantity }, { label: 'Fire oranı', value: (m) => rate(m.scrapQuantity, m.quantity) },
      ]} initial={{ sort: 'Sağlam', desc: true }}
        cells={(m) => [formatNumber(m.quantity), formatNumber(m.scrapQuantity), formatRate(m.scrapQuantity, m.quantity + m.scrapQuantity)]} />
    </>
  )
}

function OutputRow({ name, quantity, scrapQuantity }: { name: string; quantity: number; scrapQuantity: number }) {
  return (
    <tr className="tabular-nums">
      <td>{name}</td>
      <td>{formatNumber(quantity)}</td>
      <td>{formatNumber(scrapQuantity)}</td>
      <td>{formatRate(scrapQuantity, quantity + scrapQuantity)}</td>
    </tr>
  )
}

const ratios = (m: Metrics) => [m.oee, m.availability, m.performance, m.quality].map(formatPercent)
const ratioHeaders = ['OEE', 'Kullanılabilirlik', 'Performans', 'Kalite']

function Oee({ data }: { data: Report }) {
  return (
    <>
      <div className="grid gap-4 xl:grid-cols-2 print:grid-cols-2">
        <OeeCard total={data.total} previous={data.previous} period={`${formatDay(data.from)} – ${formatDay(data.to)}`} />
        <OeeChart days={data.days} />
      </div>
      <Card>
        <Heading>Vardiyalar</Heading>
        <Table headers={['Vardiya', ...ratioHeaders]}>
          {data.shifts.filter((row) => row.shift !== 0).map(({ shift, name, metrics }) => (
            <tr key={shift} className="tabular-nums"><td>{name}</td>{ratios(metrics).map((text, index) => <td key={ratioHeaders[index]}>{text}</td>)}</tr>
          ))}
        </Table>
      </Card>
      <MachineTable data={data} title="Makineler" columns={[
        { label: 'OEE', value: (m) => m.oee }, { label: 'Kullanılabilirlik', value: (m) => m.availability }, { label: 'Performans', value: (m) => m.performance }, { label: 'Kalite', value: (m) => m.quality },
      ]} initial={{ sort: 'OEE', desc: false }} cells={ratios} />
    </>
  )
}

function Stops({ data }: { data: Report }) {
  return (
    <>
      <div className="grid gap-4 md:grid-cols-3 print:grid-cols-3">
        <Kpi label="Plansız duruş" value={formatHours(data.total.stopSeconds)} note="OEE’yi düşürür" />
        <Kpi label="Planlı bakım ve kullanım dışı" value={formatHours(data.total.plannedStopSeconds)} note="OEE’ye girmez" />
        <Kpi label="İşi olmadan geçen süre" value={formatHours(data.total.idleSeconds)} note="OEE’ye girmez; planlamayla azaltılabilir" />
      </div>
      <StopReasons rows={data.stops} />
      <MachineTable data={data} title="Makineler" columns={[
        { label: 'Plansız duruş', value: (m) => m.stopSeconds }, { label: 'Planlı', value: (m) => m.plannedStopSeconds }, { label: 'Çalışma', value: (m) => m.runSeconds }, { label: 'İşi yok', value: (m) => m.idleSeconds },
      ]} initial={{ sort: 'Plansız duruş', desc: true }}
        cells={(m) => [m.stopSeconds, m.plannedStopSeconds, m.runSeconds, m.idleSeconds].map((seconds) => (seconds > 0 ? formatHours(seconds) : '—'))} />
    </>
  )
}

type MetricColumn = { label: string; value: (metrics: Metrics) => number | null }

/** Hiç üretim yoksa oran da yoktur. */
const rate = (scrap: number, good: number) => (scrap + good > 0 ? scrap / (scrap + good) : null)

function MachineTable({ data, title, columns, initial, cells }: {
  data: Report
  title: string
  columns: MetricColumn[]
  initial: SortState
  cells: (metrics: Metrics) => string[]
}) {
  const [all, setAll] = useState(false)
  const { sorting, toggleSort } = useLocalSort(initial, true)
  const column = columns.find((c) => c.label === sorting.sort)
  const rows = sortRows(data.machines, (m) => (column ? column.value(m.metrics) : m.code), sorting.desc)
  return (
    <Card>
      <Heading>{title}</Heading>
      <Table headers={[{ label: 'Makine', sort: 'Makine' }, ...columns.map(({ label }) => ({ label, sort: label })), 'İşlem']} sorting={sorting} onSort={toggleSort} empty={rows.length === 0 && 'Makine yok.'}>
        {(all ? rows : rows.slice(0, 15)).map((machine) => (
          <LinkRow key={machine.id} to={`/machines/${machine.id}`} name={machine.code} action="Detay">
            <td>{machine.code} · {machine.name}</td>
            {cells(machine.metrics).map((text, index) => <td key={columns[index].label} className="tabular-nums">{text}</td>)}
          </LinkRow>
        ))}
      </Table>
      {!all && rows.length > 15 && (
        <div className="border-t border-slate-200 p-3 text-sm">
          <Button variant="secondary" className="print:hidden" onClick={() => setAll(true)}>Bütün makineleri göster ({formatNumber(rows.length)})</Button>
          <span className="hidden print:inline">{formatNumber(rows.length)} makineden ilk 15’i gösteriliyor.</span>
        </div>
      )}
    </Card>
  )
}

const operatorColumns: { label: string; value: (row: OperatorReport) => string | number | null }[] = [
  { label: 'Operatör', value: (row) => row.name },
  { label: 'Vardiya başına standart iş', value: (row) => row.standardHoursPerShift },
  { label: 'Vardiya', value: (row) => row.shifts },
  { label: 'Sağlam', value: (row) => row.quantity },
  { label: 'Fire', value: (row) => row.scrapQuantity },
  { label: 'Fire oranı', value: (row) => rate(row.scrapQuantity, row.quantity) },
]

function Operators({ rows }: { rows: OperatorReport[] }) {
  const max = Math.max(...rows.map((row) => row.standardHoursPerShift))
  const [name, setName] = useState('')
  const { sorting, toggleSort } = useLocalSort({ sort: 'Vardiya başına standart iş', desc: true }, true)
  const column = operatorColumns.find((c) => c.label === sorting.sort)!
  const wanted = name.toLocaleLowerCase('tr')
  const shown = sortRows(rows.filter((row) => row.name.toLocaleLowerCase('tr').includes(wanted)), column.value, sorting.desc)
  return (
    <Card>
      <Heading>Operatörler</Heading>
      <p className="max-w-3xl px-5 pb-3 text-sm text-slate-600">
        Kolay ve zor ürün adil karşılaştırılsın diye adet değil, üretilen işin standart süresi esas alınır. Aynı anda birkaç makineye bakan
        operatörün vardiya başına standart süresi 8 saati aşabilir.
      </p>
      <div className="px-5 pb-3 print:hidden"><SearchInput label="Operatör ara" value={name} onChange={setName} /></div>
      <Table headers={operatorColumns.map(({ label }) => ({ label, sort: label }))} sorting={sorting} onSort={toggleSort}
        empty={shown.length === 0 && (name ? 'Bu ada uyan operatör yok.' : 'Bu tarihlerde kayıt yok.')}>
        {shown.map((row) => (
          <tr key={row.userId} className="tabular-nums">
            <td>{row.name}</td>
            <td>
              <span className="flex items-center gap-3">
                <span className="w-24 whitespace-nowrap">{formatDuration(row.standardHoursPerShift * 3600)}</span>
                <span className="h-2 w-32 rounded-full bg-slate-100"><span className="block h-full rounded-full bg-blue-600" style={{ width: `${(row.standardHoursPerShift / max) * 100}%` }} /></span>
              </span>
            </td>
            <td>{formatNumber(row.shifts)}</td>
            <td>{formatNumber(row.quantity)}</td>
            <td>{formatNumber(row.scrapQuantity)}</td>
            <td>{formatRate(row.scrapQuantity, row.quantity + row.scrapQuantity)}</td>
          </tr>
        ))}
      </Table>
    </Card>
  )
}
