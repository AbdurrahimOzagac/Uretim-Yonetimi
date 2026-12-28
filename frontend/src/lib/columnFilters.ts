/** Yazılan filtrelerin geçerli biçimi. Yarım tarih (0002 yılı gibi) veya elle bozulmuş adres sunucuya gitmez. */
export const filterRules = {
  text: () => true,
  date: (value: string) => /^\d{4}-\d{2}-\d{2}$/.test(value) && value >= '2000-01-01' && value <= '2100-12-31',
  number: (value: string) => /^\d{1,8}([.,]\d{1,2})?$/.test(value),
  id: (value: string) => /^\d{1,9}$/.test(value),
}

/** Adres çubuğundaki değeri sunucuya gidecek hâle getirir; geçersizse filtre yok sayılır. */
export const filterValue = (kind: 'date' | 'number' | 'id', value: string) => (filterRules[kind](value) ? value.replace(',', '.') : '')
