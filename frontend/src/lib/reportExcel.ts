import writeExcelFile, { type Row, type Sheet, type FileContent } from 'write-excel-file/browser'
import type { Metrics, OperatorReport, Report } from '../api/types.ts'
import { formatDate, scrapReasonLabels, stopCategoryLabels } from './format.ts'

/** Raporun üstünde yazan bilgiler: dönem, vardiya, makine. Excel'de ve yazdırılan sayfada aynıdır. */
export type ReportInfo = [label: string, value: string][]

type Column<T> = { header: string; value: (row: T) => string | number | Date | null; format?: string; width?: number }

const count = '#,##0'
const hours = '#,##0.0'
const percent = '0.0%'
const header = { fontWeight: 'bold', backgroundColor: '#e2e8f0', wrap: true, alignVertical: 'center' } as const

// Sunucu günü saatsiz verir; UTC gece yarısı sayılınca Excel'de her saat diliminde aynı gün görünür.
const day = (date: string) => new Date(`${date}T00:00:00Z`)
const scrapRate = (row: { quantity: number; scrapQuantity: number }) =>
  row.quantity + row.scrapQuantity > 0 ? row.scrapQuantity / (row.quantity + row.scrapQuantity) : null

/** Sayılar metin değil gerçek sayıdır; Excel'de toplanabilir ve grafiği çizilebilir. */
function sheet<T>(name: string, columns: Column<T>[], rows: T[]): Sheet<FileContent> {
  return {
    sheet: name,
    stickyRowsCount: 1,
    columns: columns.map((column) => ({ width: column.width ?? 15 })),
    data: [
      columns.map((column) => ({ value: column.header, ...header })),
      ...rows.map((row): Row => columns.map((column) => {
        const value = column.value(row)
        return value === null ? null : { value, format: typeof value === 'string' ? undefined : column.format }
      })),
    ],
  }
}

const metricColumns: Column<Metrics>[] = [
  { header: 'Sağlam', value: (m) => m.quantity, format: count },
  { header: 'Fire', value: (m) => m.scrapQuantity, format: count },
  { header: 'Fire oranı', value: scrapRate, format: percent },
  { header: 'OEE', value: (m) => m.oee, format: percent },
  { header: 'Kullanılabilirlik', value: (m) => m.availability, format: percent, width: 17 },
  { header: 'Performans', value: (m) => m.performance, format: percent },
  { header: 'Kalite', value: (m) => m.quality, format: percent },
  { header: 'Çalışma (saat)', value: (m) => m.runSeconds / 3600, format: hours },
  { header: 'Plansız duruş (saat)', value: (m) => m.stopSeconds / 3600, format: hours },
  { header: 'Planlı duruş (saat)', value: (m) => m.plannedStopSeconds / 3600, format: hours },
  { header: 'İşi yok (saat)', value: (m) => m.idleSeconds / 3600, format: hours },
]
const withMetrics = <T extends { metrics: Metrics }>(columns: Column<T>[]): Column<T>[] => [
  ...columns,
  ...metricColumns.map((column) => ({ ...column, value: (row: T) => column.value(row.metrics) })),
]

const infoRows = (info: ReportInfo): Row[] => [
  ...[...info, ['Alındığı zaman', formatDate(new Date().toISOString())]].map(([label, value]): Row => [{ value: label, fontWeight: 'bold' }, value]),
  [],
]

export function saveReport(report: Report, info: ReportInfo, fileName: string) {
  const summary: Sheet<FileContent> = {
    sheet: 'Özet',
    columns: [{ width: 24 }, { width: 28 }, { width: 18 }],
    data: [
      ...infoRows(info),
      ['', 'Bu dönem', 'Önceki dönem'].map((value) => ({ value, ...header })),
      ...metricColumns.map((column): Row => [
        column.header,
        ...[report.total, report.previous].map((metrics) => {
          const value = column.value(metrics)
          return value === null ? null : { value, format: column.format, align: 'right' as const }
        }),
      ]),
    ],
  }
  return writeExcelFile([
    summary,
    sheet('Günler', withMetrics<Report['days'][0]>([{ header: 'Gün', value: (row) => day(row.date), format: 'dd.mm.yyyy' }]), report.days),
    sheet('Vardiyalar', withMetrics<Report['shifts'][0]>([{ header: 'Vardiya', value: (row) => row.name }]), report.shifts),
    sheet('Makineler', withMetrics<Report['machines'][0]>([
      { header: 'Kod', value: (row) => row.code },
      { header: 'Makine', value: (row) => row.name, width: 28 },
    ]), report.machines),
    sheet<Report['products'][0]>('En çok üretilen ürünler', [
      { header: 'Stok kodu', value: (row) => row.stockCode },
      { header: 'Ürün', value: (row) => row.name, width: 32 },
      { header: 'Sağlam', value: (row) => row.quantity, format: count },
      { header: 'Fire', value: (row) => row.scrapQuantity, format: count },
      { header: 'Fire oranı', value: scrapRate, format: percent },
    ], report.products),
    sheet<Report['scrapReasons'][0]>('Fire nedenleri', [
      { header: 'Neden', value: (row) => scrapReasonLabels[row.reason], width: 24 },
      { header: 'Adet', value: (row) => row.quantity, format: count },
    ], report.scrapReasons),
    sheet<Report['stops'][0]>('Duruş nedenleri', [
      { header: 'Neden', value: (row) => stopCategoryLabels[row.category], width: 24 },
      { header: 'Süre (saat)', value: (row) => row.seconds / 3600, format: hours },
    ], report.stops),
  ]).toFile(`${fileName}.xlsx`)
}

export function saveOperators(rows: OperatorReport[], info: ReportInfo, fileName: string) {
  return writeExcelFile([
    sheet<OperatorReport>('Operatörler', [
      { header: 'Operatör', value: (row) => row.name, width: 26 },
      { header: 'Vardiya başına standart iş (saat)', value: (row) => row.standardHoursPerShift, format: hours, width: 22 },
      { header: 'Toplam standart iş (saat)', value: (row) => row.standardHours, format: hours, width: 18 },
      { header: 'Vardiya', value: (row) => row.shifts, format: count },
      { header: 'Sağlam', value: (row) => row.quantity, format: count },
      { header: 'Fire', value: (row) => row.scrapQuantity, format: count },
      { header: 'Fire oranı', value: scrapRate, format: percent },
    ], rows),
    { sheet: 'Bilgi', columns: [{ width: 24 }, { width: 32 }], data: infoRows(info) },
  ]).toFile(`${fileName}.xlsx`)
}
