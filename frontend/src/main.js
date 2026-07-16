import './style.css';

// bpmn-js stilleri
import 'bpmn-js/dist/assets/diagram-js.css';
import 'bpmn-js/dist/assets/bpmn-js.css';
import 'bpmn-js/dist/assets/bpmn-font/css/bpmn.css';

// Properties panel stilleri
import '@bpmn-io/properties-panel/dist/assets/properties-panel.css';

import BpmnModeler from 'bpmn-js/lib/Modeler';
import {
  BpmnPropertiesPanelModule,
  BpmnPropertiesProviderModule,
  ZeebePropertiesProviderModule
} from 'bpmn-js-properties-panel';
import zeebeModdle from 'zeebe-bpmn-moddle/resources/zeebe.json';

const API_BASE = 'http://localhost:5000';

// Backend ulaşılamazsa kullanılacak boş diyagram.
const EMPTY_DIAGRAM = `<?xml version="1.0" encoding="UTF-8"?>
<bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                  xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                  xmlns:dc="http://www.omg.org/spec/DD/20100524/DC"
                  xmlns:zeebe="http://camunda.org/schema/zeebe/1.0"
                  id="Definitions_1" targetNamespace="http://bpmn.io/schema/bpmn">
  <bpmn:process id="payment-approval" name="Ödeme Onay Süreci" isExecutable="true">
    <bpmn:startEvent id="StartEvent_1" />
  </bpmn:process>
  <bpmndi:BPMNDiagram id="BPMNDiagram_1">
    <bpmndi:BPMNPlane id="BPMNPlane_1" bpmnElement="payment-approval">
      <bpmndi:BPMNShape id="StartEvent_1_di" bpmnElement="StartEvent_1">
        <dc:Bounds x="160" y="120" width="36" height="36" />
      </bpmndi:BPMNShape>
    </bpmndi:BPMNPlane>
  </bpmndi:BPMNDiagram>
</bpmn:definitions>`;

const modeler = new BpmnModeler({
  container: '#canvas',
  propertiesPanel: { parent: '#properties' },
  additionalModules: [
    BpmnPropertiesPanelModule,
    BpmnPropertiesProviderModule,
    ZeebePropertiesProviderModule
  ],
  moddleExtensions: { zeebe: zeebeModdle }
});

// --- Yardımcılar -----------------------------------------------------------

const statusEl = document.getElementById('status');
const resultEl = document.getElementById('result');

function setStatus(msg, kind = '') {
  statusEl.textContent = msg;
  statusEl.className = 'status' + (kind ? ' ' + kind : '');
}

async function importXml(xml) {
  try {
    await modeler.importXML(xml);
    modeler.get('canvas').zoom('fit-viewport');
  } catch (err) {
    console.error(err);
    setStatus('Model yüklenemedi: ' + err.message, 'err');
  }
}

// --- Aksiyonlar ------------------------------------------------------------

// Backend'deki güncel BPMN'i yükle
async function loadFromBackend() {
  setStatus('Model yükleniyor…');
  try {
    const res = await fetch(`${API_BASE}/api/process/bpmn`);
    if (!res.ok) throw new Error('HTTP ' + res.status);
    const xml = await res.text();
    await importXml(xml);
    setStatus('Model yüklendi.', 'ok');
  } catch (err) {
    console.warn('Backend okunamadı, boş diyagram açılıyor:', err);
    await importXml(EMPTY_DIAGRAM);
    setStatus('Backend ulaşılamadı, boş diyagram açıldı.', 'err');
  }
}

// Düzenlenen modeli Camunda'ya deploy et
async function deploy() {
  setStatus('Deploy ediliyor…');
  try {
    const { xml } = await modeler.saveXML({ format: true });
    const res = await fetch(`${API_BASE}/api/process/deploy`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/xml' },
      body: xml
    });
    const data = await res.json();
    if (!res.ok) throw new Error(data.message || ('HTTP ' + res.status));
    const p = data.processes?.[0];
    setStatus(`Deploy edildi: ${p?.bpmnProcessId} v${p?.version}`, 'ok');
  } catch (err) {
    console.error(err);
    setStatus('Deploy hatası: ' + err.message, 'err');
  }
}

// Modeli .bpmn olarak indir
async function download() {
  const { xml } = await modeler.saveXML({ format: true });
  const blob = new Blob([xml], { type: 'application/xml' });
  const a = document.createElement('a');
  a.href = URL.createObjectURL(blob);
  a.download = 'payment-approval.bpmn';
  a.click();
  URL.revokeObjectURL(a.href);
}

// Ödeme süreci başlat
async function startPayment() {
  const amount = Number(document.getElementById('amount').value);
  const customerId = document.getElementById('customerId').value.trim();
  resultEl.textContent = 'Gönderiliyor…';
  try {
    const res = await fetch(`${API_BASE}/api/payments`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ amount, customerId })
    });
    const data = await res.json();
    if (!res.ok) throw new Error(JSON.stringify(data));
    resultEl.textContent =
      `✅ Süreç başlatıldı\nprocessInstanceKey: ${data.processInstanceKey}\n` +
      (amount <= 1000 ? '→ Otomatik onay yolu' : '→ Manuel onay yolu');

    // Kaydı "Kayıtlarım" listesine ekle ve durumunu izlemeye başla.
    addMyPayment({ key: data.processInstanceKey, amount, customerId });
    await refreshMyPayments();
  } catch (err) {
    resultEl.textContent = '❌ Hata: ' + err.message;
  }
}

// --- Rol seçici ------------------------------------------------------------
// Demo amaçlı: gerçek kimlik doğrulama yerine ekranı iki rol arasında değiştirir.
// İki tarayıcı sekmesi açıp birini Talep Eden, diğerini Onaylayan yaparak
// "başkası onaylıyor" akışını canlı izleyebilirsiniz.

let currentRole = 'requester';

function setRole(role) {
  currentRole = role;
  document.querySelectorAll('.role').forEach((btn) =>
    btn.classList.toggle('active', btn.dataset.role === role));
  document.getElementById('panel-requester').hidden = role !== 'requester';
  document.getElementById('panel-approver').hidden = role !== 'approver';
  refreshCurrentPanel();
}

function refreshCurrentPanel() {
  return currentRole === 'requester' ? refreshMyPayments() : refreshApprovals();
}

// --- Talep eden: kendi kayıtlarım -----------------------------------------
// Kayıtlar tarayıcıda (localStorage) tutulur; durum bilgisi her zaman
// backend'den (Tasklist + Operate) gelir.

const STORAGE_KEY = 'my-payments';

function loadMyPayments() {
  try {
    return JSON.parse(localStorage.getItem(STORAGE_KEY) || '[]');
  } catch {
    return [];
  }
}

function addMyPayment(payment) {
  const items = loadMyPayments();
  items.unshift({ ...payment, createdAt: new Date().toISOString() });
  localStorage.setItem(STORAGE_KEY, JSON.stringify(items.slice(0, 20)));
}

// Durum kodu → rozet metni ve rengi
const STATUS_LABELS = {
  Processing:      { text: '⏳ İşleniyor',           cls: 'badge-neutral' },
  PendingApproval: { text: '🕒 Onayda bekliyor',     cls: 'badge-wait' },
  AutoApproved:    { text: '⚡ Otomatik onaylandı',  cls: 'badge-ok' },
  Approved:        { text: '✅ Onaylandı',           cls: 'badge-ok' },
  Rejected:        { text: '⛔ Reddedildi',          cls: 'badge-err' },
  Canceled:        { text: '🚫 İptal edildi',        cls: 'badge-neutral' },
  Incident:        { text: '❗ Incident',            cls: 'badge-err' },
  Unknown:         { text: '❓ Bilinmiyor',          cls: 'badge-neutral' }
};

async function refreshMyPayments() {
  const container = document.getElementById('my-payments');
  const items = loadMyPayments();

  if (items.length === 0) {
    container.innerHTML = '<p class="empty">Henüz kayıt yok. Yukarıdan bir ödeme başlatın.</p>';
    return;
  }

  // Her kaydın güncel durumunu backend'den sor.
  const statuses = await Promise.all(items.map(async (item) => {
    try {
      const res = await fetch(`${API_BASE}/api/payments/${item.key}`);
      return res.ok ? await res.json() : null;
    } catch {
      return null;
    }
  }));

  container.innerHTML = items.map((item, i) => {
    const status = statuses[i];
    const label = STATUS_LABELS[status?.status] ?? STATUS_LABELS.Unknown;
    const reason = status?.decisionReason
      ? `<div class="card-meta">Gerekçe: ${escapeHtml(status.decisionReason)}</div>`
      : '';

    return `
      <div class="card">
        <div class="card-head">
          <span class="card-amount">${formatAmount(item.amount)}</span>
          <span class="badge ${label.cls}">${label.text}</span>
        </div>
        <div class="card-meta">Müşteri: ${escapeHtml(item.customerId)} · ${formatTime(item.createdAt)}</div>
        <div class="card-meta">instance: ${item.key}</div>
        ${reason}
      </div>`;
  }).join('');
}

// --- Onaylayan: bekleyen ödemeler -----------------------------------------

async function refreshApprovals() {
  const container = document.getElementById('approvals');
  try {
    const res = await fetch(`${API_BASE}/api/approvals`);
    if (!res.ok) throw new Error('HTTP ' + res.status);
    const approvals = await res.json();

    if (approvals.length === 0) {
      container.innerHTML = '<p class="empty">Onay bekleyen ödeme yok.</p>';
      return;
    }

    container.innerHTML = approvals.map((a) => `
      <div class="card" data-task="${a.taskId}">
        <div class="card-head">
          <span class="card-amount">${formatAmount(a.amount)}</span>
          <span class="badge badge-wait">🕒 Onay bekliyor</span>
        </div>
        <div class="card-meta">Müşteri: ${escapeHtml(a.customerId ?? '-')} · ${formatTime(a.creationDate)}</div>
        <div class="card-meta">instance: ${a.processInstanceKey}</div>
        <input type="text" class="reason" placeholder="Karar gerekçesi (isteğe bağlı)" />
        <div class="card-actions">
          <button class="primary" data-action="approve">Onayla</button>
          <button class="danger" data-action="reject">Reddet</button>
        </div>
      </div>`).join('');
  } catch (err) {
    container.innerHTML = `<p class="empty">Liste alınamadı: ${escapeHtml(err.message)}</p>`;
  }
}

// Onayla/Reddet düğmeleri (liste yeniden çizildiği için olay delegasyonu kullanılır).
document.getElementById('approvals').addEventListener('click', async (event) => {
  const button = event.target.closest('button[data-action]');
  if (!button) return;

  const card = button.closest('.card');
  const taskId = card.dataset.task;
  const approved = button.dataset.action === 'approve';
  const decisionReason = card.querySelector('.reason').value.trim();

  card.querySelectorAll('button').forEach((b) => (b.disabled = true));
  setStatus(approved ? 'Onaylanıyor…' : 'Reddediliyor…');

  try {
    const res = await fetch(`${API_BASE}/api/approvals/${taskId}/complete`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ approved, decisionReason: decisionReason || null })
    });
    const data = await res.json();

    // 409: bu ödemeye başka bir onaylayan (ya da Tasklist arayüzü) çoktan karar vermiş.
    // Hata göstermek yerine listeyi tazelemek yeterli; kayıt zaten listeden düşecek.
    if (res.status === 409) {
      setStatus(data.detail || 'Bu ödeme artık onay beklemiyor.', 'err');
      await refreshApprovals();
      return;
    }

    if (!res.ok) throw new Error(data.detail || data.title || ('HTTP ' + res.status));
    setStatus(data.message, 'ok');
    await refreshApprovals();
  } catch (err) {
    setStatus('Karar verilemedi: ' + err.message, 'err');
    card.querySelectorAll('button').forEach((b) => (b.disabled = false));
  }
});

// --- Küçük yardımcılar -----------------------------------------------------

function formatAmount(amount) {
  if (amount === null || amount === undefined) return '-';
  return Number(amount).toLocaleString('tr-TR', { style: 'currency', currency: 'TRY' });
}

function formatTime(value) {
  if (!value) return '-';
  const date = new Date(value);
  return isNaN(date) ? '-' : date.toLocaleString('tr-TR');
}

function escapeHtml(value) {
  return String(value ?? '').replace(/[&<>"']/g, (c) =>
    ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

// --- Bağlantılar -----------------------------------------------------------

document.getElementById('btn-load').addEventListener('click', loadFromBackend);
document.getElementById('btn-deploy').addEventListener('click', deploy);
document.getElementById('btn-download').addEventListener('click', download);
document.getElementById('btn-start').addEventListener('click', startPayment);
document.getElementById('btn-refresh').addEventListener('click', refreshApprovals);
document.getElementById('btn-clear').addEventListener('click', () => {
  localStorage.removeItem(STORAGE_KEY);
  refreshMyPayments();
});
document.querySelectorAll('.role').forEach((btn) =>
  btn.addEventListener('click', () => setRole(btn.dataset.role)));

// Açılışta backend'den modeli getir ve aktif paneli doldur.
loadFromBackend();
refreshCurrentPanel();

// Süreç durumu Camunda'da arka planda ilerlediği için paneli düzenli olarak tazele.
setInterval(refreshCurrentPanel, 3000);
