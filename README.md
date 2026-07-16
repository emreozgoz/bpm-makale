# Camunda 8 (BPMN) + .NET — Ödeme Onay Demosu

BPMN'i ve Camunda 8'i bir ASP.NET Core uygulamasıyla uçtan uca kullanmayı gösteren örnek proje:
süreç modelleme, .NET job worker'ları, insan onayı (user task) ve onayın uygulamanın kendi ekranından
yürütülmesi.

## Ne yapıyor?

Bir **ödeme onay süreci** (`payment-approval`) modeller ve çalıştırır:

```
Başla → Tutar Doğrulama → <Tutar ≤ 1000 ?> ── Evet ─→ Otomatik Onay ─┐
                                            └─ Hayır → Manuel Onay ───┤→ Sonuç Bildirimi → Bitti
```

- **Service task'ler** (`validate-payment`, `auto-approve`, `notify-result`) → .NET job worker'ları çalıştırır.
- **Manuel Onay** → bir insan tamamlar: Camunda **Tasklist**'ten ya da uygulamanın **kendi onay ekranından**.
- **Gateway** → `=amount <= 1000` FEEL koşuluyla dallanır.

## Onay akışı (talep eden / onaylayan)

Frontend'deki **rol seçici** ile aynı ekran iki kullanıcı gibi kullanılır:

- **🧾 Talep Eden** — ödeme başlatır, "Kayıtlarım" listesinde kendi kayıtlarının durumunu görür:
  `⏳ İşleniyor → 🕒 Onayda bekliyor → ✅ Onaylandı` (limit altındakiler `⚡ Otomatik onaylandı`).
- **✅ Onaylayan** — onay bekleyen ödemeleri görür, gerekçe yazıp **Onayla/Reddet** der.

İki tarayıcı sekmesi açıp birini talep eden, diğerini onaylayan yaparsanız akışı canlı izleyebilirsiniz.
Durum bilgisi uygulamada tutulmaz; her zaman Camunda'dan okunur:

| Soru | Kaynak |
|------|--------|
| Onay bekleyen görev var mı? Hangi kararla tamamlandı? | **Tasklist API** (`POST /v1/tasks/search`, `PATCH /v1/tasks/{id}/complete`) |
| Süreç çalışıyor mu, bitti mi? (otomatik onay yolu) | **Operate API** (`GET /v1/process-instances/{key}`) |

> Camunda verileri Elasticsearch üzerinden aktarıldığı için yeni başlatılan bir kayıt birkaç saniye
> `⏳ İşleniyor` görünebilir; ekran periyodik olarak tazelenir.

**Aynı ödemeye iki kişi karar verirse?** İlk karar kazanır. İkinci istek `409 Conflict` alır
("Görev artık onay beklemiyor... başka bir onaylayan karar vermiş olabilir") ve ekran listeyi tazeler.
Aynı şey görev Tasklist arayüzünden tamamlandığında da geçerlidir.

## Gereksinimler

- .NET SDK 9 (`global.json` ile 9.0.x'e sabitlenmiştir)
- Docker + Docker Compose

## Hızlı Başlangıç

```bash
# 1) Camunda 8'i başlat (Zeebe + Operate + Tasklist + Elasticsearch)
docker compose up -d

# 2) .NET uygulamasını çalıştır (açılışta BPMN + form deploy edilir, worker'lar bağlanır)
dotnet run --project src/PaymentApproval.Api

# 3) Otomatik onay (tutar <= 1000)
curl -X POST http://localhost:5000/api/payments -H "Content-Type: application/json" \
  -d '{ "amount": 500, "customerId": "C1" }'

# 4) Manuel onay (tutar > 1000) -> onayda bekler
curl -X POST http://localhost:5000/api/payments -H "Content-Type: application/json" \
  -d '{ "amount": 5000, "customerId": "C2" }'

# 5) Talep eden: kaydın durumunu gör  ("PendingApproval" = onayda bekliyor)
curl http://localhost:5000/api/payments/<processInstanceKey>

# 6) Onaylayan: bekleyenleri listele ve karar ver
curl http://localhost:5000/api/approvals
curl -X POST http://localhost:5000/api/approvals/<taskId>/complete -H "Content-Type: application/json" \
  -d '{ "approved": true, "decisionReason": "Müşteri limiti uygun" }'

# 7) (İsteğe bağlı) Tarayıcı arayüzü: BPMN düzenle + deploy + ödeme başlat + onayla
cd frontend && npm install && npm run dev   # -> http://localhost:5173
```

> `src/PaymentApproval.Api/PaymentApproval.Api.http` dosyasını VS Code REST Client ile de kullanabilirsiniz.

## Frontend (BPMN Modeler)

`frontend/` altında, tarayıcıda **BPMN akışını düzenleyip Camunda'ya deploy edebileceğiniz** ve **ödeme süreci
başlatabileceğiniz** bir [bpmn-js](https://bpmn.io/) uygulaması bulunur (Zeebe properties panel ile). Backend ve
Camunda ayaktayken:

```bash
cd frontend
npm install
npm run dev        # http://localhost:5173
```

Ayrıntı için [frontend/README.md](./frontend/README.md).

## Backend uçları

| Uç | Açıklama |
|----|----------|
| `POST /api/payments` | Ödeme onay süreci başlatır (process instance) |
| `GET /api/payments/{key}` | Ödemenin durumu: `Processing`, `PendingApproval`, `AutoApproved`, `Approved`, `Rejected`, `Canceled`, `Incident` |
| `GET /api/approvals` | Onay bekleyen ödemeler (tutar, müşteri, taskId) |
| `POST /api/approvals/{taskId}/complete` | Onaylar/reddeder: `{ "approved": true, "decisionReason": "..." }` |
| `GET /api/process/bpmn` | Güncel BPMN modelini (XML) döndürür |
| `POST /api/process/deploy` | Düzenlenen BPMN'i kaydeder ve Camunda'ya yeniden deploy eder |

## Arayüzler

| Bileşen | Adres | Giriş |
|---------|-------|-------|
| Uygulama arayüzü (modeler + onay) | http://localhost:5173 | — |
| Operate (izleme) | http://localhost:8081 | `demo` / `demo` |
| Tasklist (görevler) | http://localhost:8082 | `demo` / `demo` |
| Zeebe gRPC | `127.0.0.1:26500` | — |

Backend, Tasklist/Operate API'lerine aynı `demo` kullanıcısıyla bağlanır. Kullanıcı adı/parola
`appsettings.json`'da tutulmaz; varsayılan `demo`/`demo` değerleri `CamundaOptions` içindedir ve
gerekirse ortam değişkeniyle ezilir:

```bash
Camunda__Username=demo  Camunda__Password=demo  dotnet run --project src/PaymentApproval.Api
```

## Proje yapısı

```
├─ docker-compose.yaml / .env        # Camunda 8 yerel ortam (sürüm: 8.7)
├─ global.json                       # .NET SDK 9 sabitlemesi
├─ PaymentApproval.sln               # çözüm dosyası
├─ images/                           # ekran görüntüleri
├─ frontend/                         # bpmn-js modeler + ödeme/onay paneli (Vite)
│  └─ src/main.js                    # modeler, deploy, ödeme başlatma, rol seçici, onay listesi
└─ src/PaymentApproval.Api/
   ├─ Program.cs                     # BootstrapZeebe + deployment + CORS + endpoint
   ├─ Resources/*.bpmn, *.form       # süreç modeli + user task formu
   ├─ Workers/                       # 3 job worker
   ├─ Endpoints/                     # Payment + Approval + Process uçları
   ├─ Services/                      # Tasklist/Operate istemcileri + PaymentStatusService
   └─ Models/                        # süreç değişkenleri + onay/durum modelleri
```

## Kullanılan paketler

- [`zb-client`](https://www.nuget.org/packages/zb-client/) — Zeebe C# gRPC istemcisi
- [`zb-client-accelerator`](https://github.com/camunda-community-hub/zeebe-client-csharp-accelerator) — worker'ları DI ile otomatik bağlayan katman

## Temizlik

```bash
docker compose down       # durdur
docker compose down -v    # durdur + verileri sil
```
