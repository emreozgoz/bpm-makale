# Ödeme Onay — BPMN Modeler (Frontend)

Tarayıcıda BPMN akışını **düzenleyip Camunda'ya deploy edebileceğiniz** ve **ödeme süreci başlatabileceğiniz**
küçük bir tek sayfa uygulaması. [bpmn-js](https://bpmn.io/toolkit/bpmn-js/) modeler + Camunda (Zeebe)
**properties panel** ile kuruludur.

## Özellikler

- **Görsel modeler**: Sürükle-bırak ile BPMN düzenleme.
- **Zeebe properties panel**: Service task `job type`, gateway FEEL koşulu, user task formu gibi Camunda 8'e
  özgü alanları sağ panelden düzenleme.
- **Modeli Yükle**: Backend'deki güncel `payment-approval.bpmn`'i getirir.
- **Deploy Et**: Düzenlenen modeli backend üzerinden Camunda'ya yeniden dağıtır (ve diske kaydeder).
- **İndir**: Modeli `.bpmn` olarak indirir.
- **Rol seçici**: Aynı ekranı iki kullanıcı gibi kullanmayı sağlar (gerçek login yerine demo amaçlı).
  - **🧾 Talep Eden**: `amount` / `customerId` ile `POST /api/payments` çağırır; "Kayıtlarım" listesinde
    her kaydın durumunu `GET /api/payments/{key}` ile yoklayarak gösterir (`🕒 Onayda bekliyor` vb.).
  - **✅ Onaylayan**: `GET /api/approvals` ile bekleyen ödemeleri listeler, `POST /api/approvals/{taskId}/complete`
    ile onaylar/reddeder.

> "Kayıtlarım" listesi tarayıcıda (localStorage) tutulur — yalnızca hangi süreçleri izleyeceğimizi
> hatırlamak için. Kaydın **durumu** her zaman backend üzerinden Camunda'dan okunur.

İki tarayıcı sekmesi açıp birini Talep Eden, diğerini Onaylayan yaparak akışı canlı izleyebilirsiniz.

## Çalıştırma

> Önce backend (`http://localhost:5000`) ve Camunda (`docker compose up -d`) ayakta olmalı.

```bash
cd frontend
npm install
npm run dev
```

Ardından tarayıcıda **http://localhost:5173** adresini açın.

## Yapılandırma

- Backend adresi `src/main.js` içindeki `API_BASE` sabitidir (varsayılan `http://localhost:5000`).
- Backend CORS politikası `http://localhost:5173`'e izin verir (`Program.cs`).

## Üretim derlemesi

```bash
npm run build      # dist/ klasörüne statik çıktı üretir
npm run preview    # derlenen çıktıyı yerelde önizler
```
