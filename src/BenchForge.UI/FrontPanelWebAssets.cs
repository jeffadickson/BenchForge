namespace BenchForge.UI;

/// <summary>
/// Self-contained, zero-CDN HTML5 + Web Components front panel served by <see cref="BenchFrontPanelServer"/>
/// for air-gapped private lab networks. Automatically renders instrument controls from <see cref="BenchFrontPanelSnapshot"/>.
/// </summary>
public static class FrontPanelWebAssets
{
    /// <summary>Complete standalone HTML5 + CSS + Web Component front-panel application.</summary>
    public const string IndexHtml = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>BenchForge — Live Instrument Front Panel</title>
<style>
  :root {
    --bg: #0b0f17;
    --panel: #131b29;
    --panel-border: #25334a;
    --text: #e6edf7;
    --muted: #8ea3bf;
    --accent: #38bdf8;
    --ok: #22c55e;
    --warn: #f59e0b;
    --danger: #ef4444;
    --mono: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  }
  * { box-sizing: border-box; }
  body { margin: 0; font-family: system-ui, -apple-system, Segoe UI, sans-serif; background: var(--bg); color: var(--text); }
  header {
    position: sticky; top: 0; z-index: 20;
    display: flex; flex-wrap: wrap; gap: 12px; align-items: center; justify-content: space-between;
    padding: 12px 20px; background: #0f1623; border-bottom: 1px solid var(--panel-border);
  }
  .brand { display: flex; align-items: center; gap: 10px; font-weight: 700; font-size: 1.05rem; letter-spacing: 0.02em; }
  .pill { font-family: var(--mono); font-size: 0.78rem; padding: 3px 8px; border-radius: 999px; border: 1px solid var(--panel-border); color: var(--muted); }
  .pill.live { color: var(--ok); border-color: #166534; background: rgba(34,197,94,0.1); }
  .pill.warn { color: var(--warn); border-color: #854d0e; background: rgba(245,158,11,0.12); }
  .pill.fault { color: var(--danger); border-color: #991b1b; background: rgba(239,68,68,0.15); }
  .toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
  button {
    cursor: pointer; border: 1px solid var(--panel-border); background: #1a2538; color: var(--text);
    padding: 6px 11px; border-radius: 6px; font-size: 0.82rem; font-weight: 600;
  }
  button:hover { border-color: var(--accent); }
  button.primary { background: #0284c7; border-color: #38bdf8; }
  button.on { background: #15803d; border-color: #22c55e; }
  button.estop {
    background: linear-gradient(180deg, #dc2626, #991b1b); border: 2px solid #fca5a5;
    color: #fff; font-weight: 800; padding: 8px 18px; letter-spacing: 0.06em;
  }
  button.estop:hover { filter: brightness(1.12); }
  main { display: grid; grid-template-columns: 1fr 310px; gap: 16px; padding: 16px 20px; align-items: start; }
  @media (max-width: 1020px) { main { grid-template-columns: 1fr; } }
  .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(310px, 1fr)); gap: 14px; }
  .card {
    background: var(--panel); border: 1px solid var(--panel-border); border-radius: 10px;
    padding: 14px; display: flex; flex-direction: column; gap: 10px;
  }
  .card.energized { border-color: var(--ok); box-shadow: 0 0 0 1px rgba(34,197,94,0.25); }
  .card.tripped { border-color: var(--danger); box-shadow: 0 0 0 1px rgba(239,68,68,0.4); }
  .card-head { display: flex; justify-content: space-between; align-items: baseline; gap: 8px; }
  .role { font-family: var(--mono); font-size: 0.96rem; font-weight: 700; color: var(--accent); }
  .meta { font-size: 0.74rem; color: var(--muted); }
  .readouts { display: grid; grid-template-columns: repeat(auto-fit, minmax(115px, 1fr)); gap: 8px; }
  .readout {
    background: #0a101a; border: 1px solid #1e2c42; border-radius: 7px; padding: 8px 10px;
  }
  .readout-label { font-size: 0.7rem; color: var(--muted); text-transform: uppercase; letter-spacing: 0.05em; }
  .readout-val { font-family: var(--mono); font-size: 1.15rem; font-weight: 700; margin-top: 2px; color: #e2f5ff; }
  .readout-val.warn { color: var(--warn); }
  .readout-val.fault { color: var(--danger); }
  .limits { font-family: var(--mono); font-size: 0.72rem; color: #fda4af; background: rgba(239,68,68,0.08); border: 1px solid rgba(239,68,68,0.25); padding: 5px 8px; border-radius: 6px; }
  .controls { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; }
  .controls label { font-size: 0.74rem; color: var(--muted); display: flex; align-items: center; gap: 4px; }
  .controls input[type="number"], .controls input[type="text"] {
    width: 78px; background: #0a101a; color: var(--text); border: 1px solid var(--panel-border);
    border-radius: 5px; padding: 4px 6px; font-family: var(--mono); font-size: 0.8rem;
  }
  svg.plot { width: 100%; height: 68px; background: #080d15; border: 1px solid #1d2a3f; border-radius: 6px; }
  aside {
    background: var(--panel); border: 1px solid var(--panel-border); border-radius: 10px;
    padding: 14px; position: sticky; top: 72px; max-height: calc(100vh - 96px); overflow-y: auto;
  }
  aside h3 { margin: 0 0 10px 0; font-size: 0.9rem; color: var(--muted); text-transform: uppercase; letter-spacing: 0.05em; }
  .toast {
    display: none; margin: 10px 20px 0; padding: 10px 14px; border-radius: 8px; font-family: var(--mono); font-size: 0.82rem;
  }
  .toast.err { display: block; background: rgba(239,68,68,0.16); border: 1px solid var(--danger); color: #fecaca; }
  .toast.ok { display: block; background: rgba(34,197,94,0.14); border: 1px solid var(--ok); color: #bbf7d0; }
  .log-item { padding: 7px 0; border-bottom: 1px solid #1f2b3f; font-size: 0.78rem; }
  .log-item .code { font-family: var(--mono); font-weight: 700; }
  .log-item.fail .code { color: var(--danger); }
  .log-item.ok .code { color: var(--ok); }
</style>
</head>
<body>
<header>
  <div class="brand">
    <span>BENCHFORGE</span>
    <span id="bench-name" class="pill">connecting...</span>
    <span id="stream-badge" class="pill live">LIVE</span>
    <span id="clock-badge" class="pill">t = 0.0 s</span>
  </div>
  <div class="toolbar">
    <button onclick="sendCmd({action:'sim_advance', seconds:1})">+1 s</button>
    <button onclick="sendCmd({action:'sim_advance', seconds:10})">+10 s</button>
    <button onclick="sendCmd({action:'sim_advance', seconds:60})">+60 s</button>
    <button class="estop" onclick="sendCmd({action:'estop'})">E-STOP / SAFE ALL</button>
  </div>
</header>

<div id="toast" class="toast"></div>

<main>
  <section id="panel-grid" class="grid"></section>
  <aside>
    <h3>Railroad Audit &amp; Fault Rail</h3>
    <div id="activity-log"><div class="meta">No operator commands yet.</div></div>
  </aside>
</main>

<script>
const apiBase = window.location.pathname.replace(/\/+$/, '');
let lastSnapshot = null;

function esc(s) {
  return String(s ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
}

function showToast(ok, text) {
  const el = document.getElementById('toast');
  el.className = 'toast ' + (ok ? 'ok' : 'err');
  el.textContent = text;
}

async function sendCmd(payload) {
  try {
    const res = await fetch(apiBase + '/api/frontpanel/command', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
    const data = await res.json();
    if (data.snapshot) render(data.snapshot);
    showToast(Boolean(data.succeeded), data.succeeded
      ? data.message
      : `[${data.errorCode || 'ERR'}] ${data.message}${data.remedy ? ' — ' + data.remedy : ''}`);
  } catch (err) {
    showToast(false, 'Transport error: ' + err.message);
  }
}

function renderSparkline(points, stroke) {
  if (!points || points.length < 2) return '';
  const vals = points.map(p => typeof p === 'number' ? p : p.value);
  let min = Math.min(...vals), max = Math.max(...vals);
  if (Math.abs(max - min) < 1e-9) { min -= 1; max += 1; }
  const w = 280, h = 60, pad = 4;
  const coords = vals.map((v, i) => {
    const x = pad + (i / (vals.length - 1)) * (w - 2 * pad);
    const y = h - pad - ((v - min) / (max - min)) * (h - 2 * pad);
    return `${x.toFixed(1)},${y.toFixed(1)}`;
  }).join(' ');
  return `<svg class="plot" viewBox="0 0 ${w} ${h}" preserveAspectRatio="none"><polyline fill="none" stroke="${stroke}" stroke-width="1.8" points="${coords}"/></svg>`;
}

function formatLimits(lim) {
  if (!lim) return '';
  const parts = [];
  if (lim.maxVoltageV != null) parts.push(`V≤${lim.maxVoltageV}V`);
  if (lim.maxCurrentA != null) parts.push(`I≤${lim.maxCurrentA}A`);
  if (lim.maxPowerW != null) parts.push(`P≤${lim.maxPowerW}W`);
  if (lim.minTemperatureC != null || lim.maxTemperatureC != null) parts.push(`T:[${lim.minTemperatureC ?? '-∞'},${lim.maxTemperatureC ?? '∞'}]°C`);
  if (lim.maxFrequencyHz != null) parts.push(`f≤${(lim.maxFrequencyHz/1e6).toFixed(1)}MHz`);
  if (lim.minResistanceOhm != null) parts.push(`R≥${lim.minResistanceOhm}Ω`);
  if (lim.autoSafeOnViolation) parts.push('AUTO-SAFE');
  return parts.length ? `<div class="limits">HARD LIMITS: ${esc(parts.join(' · '))}</div>` : '';
}

function renderControls(p) {
  const role = esc(p.role);
  if (p.instrumentClass === 'PSU' || p.instrumentClass === 'SMU') {
    const v = p.setpoints?.voltageV ?? 0;
    const i = p.setpoints?.currentA ?? 1;
    const maxV = p.hardLimits?.maxVoltageV ?? 60;
    const maxI = p.hardLimits?.maxCurrentA ?? 10;
    return `<div class="controls">
      <label>V <input id="v-${role}" type="number" step="0.5" value="${v}" max="${maxV}" /></label>
      <label>I <input id="i-${role}" type="number" step="0.1" value="${i}" max="${maxI}" /></label>
      <button class="primary" onclick="sendCmd({action:'psu_set', role:'${role}', voltageV:Number(document.getElementById('v-${role}').value), currentA:Number(document.getElementById('i-${role}').value)})">Set</button>
      <button class="${p.outputEnabled ? 'on' : ''}" onclick="sendCmd({action:'psu_set', role:'${role}', enabled:${!p.outputEnabled}})">${p.outputEnabled ? 'Output ON' : 'Output OFF'}</button>
    </div>`;
  }
  if (p.instrumentClass === 'THERMAL') {
    const t = (p.setpoints?.temperatureC ?? 25).toFixed(1);
    return `<div class="controls">
      <label>Setpoint °C <input id="t-${role}" type="number" step="5" value="${t}" /></label>
      <button class="primary" onclick="sendCmd({action:'thermal_set', role:'${role}', temperatureC:Number(document.getElementById('t-${role}').value)})">Apply</button>
    </div>`;
  }
  if (p.instrumentClass === 'ELOAD') {
    const i = p.setpoints?.currentA ?? 0;
    return `<div class="controls">
      <label>Sink A <input id="el-${role}" type="number" step="0.25" value="${i}" /></label>
      <button class="primary" onclick="sendCmd({action:'eload_set', role:'${role}', currentA:Number(document.getElementById('el-${role}').value), enabled:true})">Sink</button>
      <button onclick="sendCmd({action:'eload_set', role:'${role}', enabled:false})">Off</button>
    </div>`;
  }
  if (p.instrumentClass === 'SWITCH') {
    const closed = (p.closedRoutes || []).some(r => r.includes('BUS_A'));
    return `<div class="controls">
      <button class="${closed ? 'on' : ''}" onclick="sendCmd({action:'switch_toggle', role:'${role}', fromTerminal:'BUS_A', toTerminal:'UUT_V', enabled:${!closed}})">${closed ? 'Disconnect BUS_A→UUT_V' : 'Connect BUS_A→UUT_V'}</button>
    </div>`;
  }
  if (p.instrumentClass === 'DIO') {
    const pins = p.digitalPins || { ARM_CMD: false, TEST_EN: false };
    return `<div class="controls">` + Object.entries(pins).map(([pin, val]) =>
      `<button class="${val ? 'on' : ''}" onclick="sendCmd({action:'dio_write', role:'${role}', pinName:'${esc(pin)}', enabled:${!val}})">${esc(pin)}: ${val ? 'HIGH' : 'LOW'}</button>`
    ).join('') + `</div>`;
  }
  if (p.instrumentClass === 'INTERLOCK') {
    return `<div class="controls">
      <button class="primary" onclick="sendCmd({action:'interlock_kick', role:'${role}'})">Kick Watchdog</button>
      <button onclick="sendCmd({action:'interlock_trip', role:'${role}', note:'Front-panel trip'})">Trip</button>
      <button class="on" onclick="sendCmd({action:'interlock_reset', role:'${role}', note:'Front-panel verified safe'})">Reset &amp; Arm</button>
    </div>`;
  }
  return '';
}

function render(snap) {
  lastSnapshot = snap;
  document.getElementById('bench-name').textContent = `${snap.benchName} (${snap.panels.length} roles)`;
  document.getElementById('clock-badge').textContent = `t = ${snap.simulationClock.elapsedSeconds.toFixed(1)} s (${snap.simulationClock.mode})`;

  const grid = document.getElementById('panel-grid');
  grid.innerHTML = snap.panels.map(p => {
    const cls = p.interlockTripped ? 'card tripped' : (p.outputEnabled ? 'card energized' : 'card');
    const readouts = (p.readings || []).map(r =>
      `<div class="readout"><div class="readout-label">${esc(r.label)}</div><div class="readout-val ${esc(r.status)}">${esc(r.formatted)}</div></div>`
    ).join('');
    const plot = p.waveformVolts && p.waveformVolts.length > 2
      ? renderSparkline(p.waveformVolts, '#38bdf8')
      : (p.stripChart && p.stripChart.length > 2 ? renderSparkline(p.stripChart, '#22c55e') : '');
    return `<article class="${cls}">
      <div class="card-head">
        <div><div class="role">${esc(p.role)}</div><div class="meta">${esc(p.instrumentClass)} · ${esc(p.model)} · ${esc(p.backend)}</div></div>
        <span class="pill ${p.interlockTripped ? 'fault' : (p.complianceTripped ? 'warn' : (p.outputEnabled ? 'live' : ''))}">${esc(p.statusText)}</span>
      </div>
      <div class="readouts">${readouts}</div>
      ${plot}
      ${formatLimits(p.hardLimits)}
      ${renderControls(p)}
    </article>`;
  }).join('');

  const log = document.getElementById('activity-log');
  if (!snap.recentActivity || snap.recentActivity.length === 0) {
    log.innerHTML = '<div class="meta">No operator commands yet.</div>';
  } else {
    log.innerHTML = snap.recentActivity.map(a =>
      `<div class="log-item ${a.succeeded ? 'ok' : 'fail'}">
        <div class="code">${esc(a.role)} · ${esc(a.action)}${a.errorCode ? ' [' + esc(a.errorCode) + ']' : ''}</div>
        <div class="meta">${esc(a.message)}</div>
      </div>`
    ).join('');
  }
}

async function boot() {
  try {
    const res = await fetch(apiBase + '/api/frontpanel/snapshot');
    render(await res.json());
  } catch (e) { showToast(false, 'Initial snapshot failed: ' + e.message); }

  if (typeof EventSource !== 'undefined') {
    const es = new EventSource(apiBase + '/api/frontpanel/events');
    es.onmessage = ev => {
      try { render(JSON.parse(ev.data)); } catch {}
    };
    es.onerror = () => {
      document.getElementById('stream-badge').textContent = 'RECONNECTING';
      document.getElementById('stream-badge').className = 'pill warn';
    };
    es.onopen = () => {
      document.getElementById('stream-badge').textContent = 'LIVE SSE';
      document.getElementById('stream-badge').className = 'pill live';
    };
  }
}
boot();
</script>
</body>
</html>
""";
}
