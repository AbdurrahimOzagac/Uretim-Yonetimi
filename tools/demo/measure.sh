#!/usr/bin/env bash
# Her adresi bir kez ısındırır, sonra 7 kez çağırıp ortanca ve en yavaş süreyi (ms) yazar.
# Kullanım: bash tools/demo/measure.sh [adres]  (admin şifresini .env dosyasından okur)
cd "$(dirname "$0")/../.."
PASSWORD=${PASSWORD:-$(sed -n "s/^ADMIN_PASSWORD=//p" .env | tr -d "\r")}
base=${1:-http://localhost:8081}
jar=$(mktemp); trap 'rm -f "$jar"' EXIT
code=$(printf '{"userName":"admin","password":"%s"}' "$PASSWORD" |
  curl -s -o /dev/null -w '%{http_code}' -c "$jar" -H 'Content-Type: application/json' -d @- "$base/api/auth/login")
[ "$code" = 204 ] || { echo "Giriş yapılamadı ($code). PASSWORD doğru mu?"; exit 1; }
get() { curl -s -b "$jar" "$@"; }
measure() {
  get -o /dev/null "$base$2"
  times=$(for _ in 1 2 3 4 5 6 7; do get -o /dev/null -w '%{http_code} %{time_total}\n' "$base$2"; done)
  if echo "$times" | grep -qv '^200'; then echo "HATA  $1: $(echo "$times" | cut -d' ' -f1 | sort -u | tr '\n' ' ')"; return; fi
  echo "$times" | awk '{print $2 * 1000}' | sort -n | awk -v n="$1" '{a[NR]=$1} END {printf "%7.0f %7.0f  %s\n", a[4], a[NR], n}'
}
day() { date -d "$1" +%F; }
order=$(get "$base/api/work-orders?status=Completed" | grep -o '"id":[0-9]*' | tail -1 | cut -d: -f2)
echo "ortanca en yavaş (ms)"
measure "İş emirleri, ilk sayfa"           "/api/work-orders"
measure "İş emirleri, 500. (son) sayfa"    "/api/work-orders?page=500"
measure "Filtre: devam eden"               "/api/work-orders?status=InProgress"
measure "Filtre: tamamlanan"               "/api/work-orders?status=Completed"
measure "Filtre: makine + durum"           "/api/work-orders?machineId=1&status=Completed"
measure "Filtre: ürün"                     "/api/work-orders?productId=1"
measure "Filtre: son 7 gün"                "/api/work-orders?createdFrom=$(day '-6 days')&createdTo=$(day today)"
measure "Arama: tek ürün kodu"             "/api/work-orders?search=STK-09000"
measure "Arama: yaygın kelime"             "/api/work-orders?search=somun"
measure "Arama: iş emri numarası"          "/api/work-orders?search=%23$order"
measure "Arama: sonuç yok"                 "/api/work-orders?search=yokboylebirsey"
measure "Geciken işler"                    "/api/work-orders?overdue=true&sort=dueDate&desc=false"
measure "Sıralama: öncelik, tüm işler"     "/api/work-orders?sort=priority&desc=false"
measure "Sıralama: termin, tüm işler"      "/api/work-orders?sort=dueDate&desc=false"
measure "Sıralama: ilerleme, tüm işler"    "/api/work-orders?sort=progress"
measure "İş emri detayı"                   "/api/work-orders/$order"
measure "Detaydaki üretim kayıtları"       "/api/work-orders/$order/production-records"
measure "Makine listesi"                   "/api/machines"
measure "Makine durum özeti"               "/api/machines/1/status-summary"
measure "Ürün arama"                       "/api/products?search=somun"
measure "Dashboard sayıları"               "/api/dashboard"
measure "Canlı makine panosu"              "/api/dashboard/machines"
measure "Rapor: bugün"                     "/api/reports?from=$(day today)&to=$(day today)"
measure "Rapor: 30 gün"                    "/api/reports"
measure "Rapor: 1 yıl"                     "/api/reports?from=$(day '-364 days')&to=$(day today)"
measure "Operatörler: 30 gün"              "/api/reports/operators"
measure "Operatörler: 1 yıl"               "/api/reports/operators?from=$(day '-364 days')&to=$(day today)"
