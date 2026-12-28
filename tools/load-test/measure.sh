#!/usr/bin/env bash
# Her adresi bir kez ısındırır, sonra 7 kez çağırıp ortanca ve en yavaş süreyi (ms) yazar.
base=${1:-http://localhost:5090}
measure() {
  curl -s -o /dev/null "$base$2"
  times=$(for _ in 1 2 3 4 5 6 7; do curl -s -o /dev/null -w '%{http_code} %{time_total}\n' "$base$2"; done)
  if echo "$times" | grep -qv '^200'; then echo "HATA  $1: $(echo "$times" | cut -d' ' -f1 | sort -u | tr '\n' ' ')"; return; fi
  echo "$times" | awk '{print $2 * 1000}' | sort -n | awk -v n="$1" '{a[NR]=$1} END {printf "%7.0f %7.0f  %s\n", a[4], a[NR], n}'
}
echo "ortanca en yavaş (ms)"
measure "Liste, ilk sayfa"                 "/api/work-orders"
measure "Liste, 1.000. sayfa"              "/api/work-orders?page=1000"
measure "Liste, 50.000. (son) sayfa"       "/api/work-orders?page=50000"
measure "Filtre: devam eden"               "/api/work-orders?status=InProgress"
measure "Filtre: tamamlanan (930 bin)"     "/api/work-orders?status=Completed"
measure "Filtre: makine + durum"           "/api/work-orders?machineId=1&status=Completed"
measure "Filtre: ürün"                     "/api/work-orders?productId=1"
measure "Arama: tek ürün kodu"             "/api/work-orders?search=STK-009000"
measure "Arama: yaygın kelime (vida)"      "/api/work-orders?search=vida"
measure "Arama: iş emri numarası"          "/api/work-orders?search=%23500000"
measure "Arama: sonuç yok"                 "/api/work-orders?search=yokboylebirsey"
measure "İş emri detayı"                   "/api/work-orders/500000"
measure "Detaydaki üretim kayıtları"       "/api/work-orders/500000/production-records"
measure "Ürün arama"                       "/api/products?search=vida"
measure "Makine listesi"                   "/api/machines"
measure "Geciken işler"                    "/api/work-orders?overdue=true&sort=dueDate&desc=false"
measure "Öncelik sırası, devam eden"       "/api/work-orders?status=InProgress&sort=priority&desc=false"
measure "Öncelik sırası, tüm işler"        "/api/work-orders?sort=priority&desc=false"
measure "Termin sırası, tüm işler"         "/api/work-orders?sort=dueDate&desc=false"
measure "Makine durum özeti"               "/api/machines/1/status-summary"
measure "Makine durum geçmişi"             "/api/machines/1/status-changes"
measure "Ürün kategorileri"                "/api/products/categories"
measure "Dashboard"                        "/api/dashboard"
measure "Üretim raporu, 30 gün"            "/api/dashboard/production"
measure "Üretim raporu, 1 yıl"             "/api/dashboard/production?from=$(date -d '-364 days' +%F)&to=$(date +%F)"
