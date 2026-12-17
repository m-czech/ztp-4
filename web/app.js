"use strict";

// ---------------------------------------------------------------- API
async function api(path) {
  const response = await fetch(`/api${path}`);
  if (!response.ok) {
    const problem = await response.json().catch(() => ({}));
    throw new Error(problem.detail || problem.title || `${response.status} ${response.statusText}`);
  }
  return response.json();
}

const $ = (id) => document.getElementById(id);
const fmt = (v, digits = 1) => (v === null || v === undefined ? "–" : Number(v).toFixed(digits));

// ---------------------------------------------------------------- stan
const state = { datasets: [], variables: new Map(), dataset: null, runs: [], steps: [] };

function current() {
  return {
    dataset: $("dataset").value,
    run: $("run").value,
    variable: $("variable").value,
    step: state.steps[Number($("step").value)] ?? 0,
    product: productId(),
  };
}

function productId() {
  if (!state.dataset?.isEnsemble) return "";
  const kind = $("product").value;
  if (kind === "member") return `member-${$("member").value}`;
  if (kind.startsWith("prob")) return `${kind}-${Number($("threshold").value) || 0}`;
  return kind;
}

function fieldPath(c = current()) {
  return `/datasets/${c.dataset}/runs/${c.run}/steps/${c.step}/${c.variable}`;
}

function withProduct(url, c = current()) {
  if (!c.product) return url;
  return url + (url.includes("?") ? "&" : "?") + `product=${encodeURIComponent(c.product)}`;
}

// ---------------------------------------------------------------- mapa
const map = L.map("map", { worldCopyJump: true, minZoom: 2 }).setView([52, 19], 5);
L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
  maxZoom: 12,
  attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> · dane: NOAA NCEP, ECMWF',
}).addTo(map);
const overlay = L.tileLayer("", { opacity: Number($("opacity").value), maxZoom: 12, maxNativeZoom: 8 }).addTo(map);

// ---------------------------------------------------------------- odświeżanie
let refreshToken = 0;

async function refresh() {
  const token = ++refreshToken;
  const c = current();
  if (!c.run) return;

  updateStepLabel();
  updateLinks();
  setStatus("Pobieranie i dekodowanie danych…", "busy");

  // Najpierw jeden kafelek: pobiera dane na serwerze i pokazuje ewentualny błąd (np. brak pola).
  const probe = await fetch(withProduct(`/api${fieldPath(c)}/tiles/0/0/0.png`, c));
  if (token !== refreshToken) return;
  if (!probe.ok) {
    const problem = await probe.json().catch(() => ({}));
    overlay.setUrl("");
    setStatus(problem.detail || `Błąd ${probe.status}`, "error");
    return;
  }

  overlay.setUrl(withProduct(`/api${fieldPath(c)}/tiles/{z}/{x}/{y}.png`, c));
  setStatus("");
  await updateLegend(c);
}

function setStatus(text, kind = "") {
  $("status").textContent = text;
  $("status").className = kind;
}

function updateStepLabel() {
  const c = current();
  const run = parseRun(c.run);
  if (!run) return;
  const valid = new Date(run.getTime() + c.step * 3600_000);
  $("step-label").textContent = `+${c.step} h · ${valid.toLocaleString("pl-PL", {
    weekday: "short", day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit",
  })}`;
}

function updateLinks() {
  const c = current();
  const b = map.getBounds();
  const west = Math.max(b.getWest(), -540), east = Math.min(b.getEast(), west + 360);
  const bbox = [west, Math.max(b.getSouth(), -85), east, Math.min(b.getNorth(), 85)].map((v) => v.toFixed(2)).join(",");
  const width = Math.min(map.getSize().x, 4096);
  $("png-link").href = withProduct(`/api${fieldPath(c)}/map.png?bbox=${bbox}&width=${width}&graticule=10`, c);
  $("json-link").href = withProduct(`/api${fieldPath(c)}?bbox=${bbox}&stride=4`, c);
}

async function updateLegend(c) {
  const legend = await api(withProduct(`/variables/${c.variable}/legend`, c));
  const stops = legend.stops;
  const min = stops[0].value, max = stops[stops.length - 1].value;
  const pos = (v) => ((v - min) / (max - min)) * 100;
  const gradient = stops.map((s) => `${s.color} ${pos(s.value).toFixed(1)}%`).join(", ");
  $("legend-bar").innerHTML = `<div style="background: linear-gradient(to right, ${gradient})"></div>`;
  $("legend-ticks").innerHTML = stops
    .filter((_, i) => stops.length <= 7 || i % 2 === 0 || i === stops.length - 1)
    .map((s) => `<span style="left:${pos(s.value)}%">${s.value}</span>`).join("");
  const variable = state.variables.get(c.variable);
  const product = c.product && !c.product.startsWith("member") ? ` – ${$("product").selectedOptions[0].text}` : "";
  $("legend-title").textContent = `${variable.name}${product} [${legend.unit}]`;
}

// ---------------------------------------------------------------- punkt
map.on("click", async (e) => {
  const c = current();
  const { lat, lng } = e.latlng;
  const lon = ((((lng + 180) % 360) + 360) % 360) - 180;
  const popup = L.popup().setLatLng(e.latlng).setContent("Ładowanie…").openOn(map);
  try {
    const p = await api(withProduct(`${fieldPath(c)}/point?lat=${lat.toFixed(4)}&lon=${lon.toFixed(4)}`, c));
    popup.setContent(pointHtml(p));
  } catch (error) {
    popup.setContent(`<span class="error">${error.message}</span>`);
  }
});

function pointHtml(p) {
  const unit = p.field.unit;
  let html = `<div class="point"><h3>${p.lat.toFixed(2)}°, ${p.lon.toFixed(2)}° · ${p.field.productName}</h3>
    <div class="value">${fmt(p.value)} ${unit}</div>`;
  if (p.ensemble) {
    const e = p.ensemble;
    const vUnit = state.variables.get(p.field.variable).unit;
    html += `<table>
      <tr><td>Członkowie</td><td>${p.members.length}</td></tr>
      <tr><td>Min / Średnia / Max</td><td>${fmt(e.min)} / ${fmt(e.mean)} / ${fmt(e.max)} ${vUnit}</td></tr>
      <tr><td>Rozrzut</td><td>${fmt(e.spread)} ${vUnit}</td></tr></table>${membersSvg(p.members, e)}`;
  }
  return html + "</div>";
}

/** Rozkład członków wiązki jako kropki na osi wartości. */
function membersSvg(members, e) {
  const w = 220, h = 34, pad = 8;
  const span = e.max - e.min || 1;
  const x = (v) => pad + ((v - e.min) / span) * (w - 2 * pad);
  const dots = members.filter((m) => m.value !== null)
    .map((m) => `<circle cx="${x(m.value).toFixed(1)}" cy="14" r="3.5" fill="#1f6fb2" fill-opacity="0.45"><title>#${m.member}: ${fmt(m.value)}</title></circle>`)
    .join("");
  return `<svg width="${w}" height="${h}">
    <line x1="${pad}" y1="14" x2="${w - pad}" y2="14" stroke="#c4ccd4"/>
    <line x1="${x(e.mean)}" y1="5" x2="${x(e.mean)}" y2="23" stroke="#b3261e" stroke-width="2"/>
    ${dots}
    <text x="${pad}" y="32" font-size="10" fill="#5b6b7b">${fmt(e.min)}</text>
    <text x="${w - pad}" y="32" font-size="10" fill="#5b6b7b" text-anchor="end">${fmt(e.max)}</text></svg>`;
}

// ---------------------------------------------------------------- formularz
function parseRun(run) {
  const m = /^(\d{4})(\d{2})(\d{2})(\d{2})$/.exec(run);
  return m ? new Date(Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4])) : null;
}

function fillSelect(select, items, keep) {
  const previous = keep ? select.value : null;
  select.innerHTML = items.map(([value, text]) => `<option value="${value}">${text}</option>`).join("");
  if (previous && items.some(([value]) => String(value) === previous)) select.value = previous;
}

async function onDatasetChange() {
  state.dataset = state.datasets.find((d) => d.id === $("dataset").value);
  const d = state.dataset;

  fillSelect($("variable"), d.variables.map((id) => [id, state.variables.get(id).name]), true);
  fillSelect($("member"), d.members.map((m) => [m, m === 0 ? "0 (kontrolny)" : m]), true);
  $("ensemble").hidden = !d.isEnsemble;

  const stepIndex = Number($("step").value), oldStep = state.steps[stepIndex];
  state.steps = d.steps;
  $("step").max = d.steps.length - 1;
  const nearest = d.steps.findIndex((s) => s >= (oldStep ?? 0));
  $("step").value = nearest < 0 ? 0 : nearest;

  setStatus("Wyszukiwanie dostępnych startów modelu…", "busy");
  try {
    const { runs } = await api(`/datasets/${d.id}/runs`);
    fillSelect($("run"), runs.map((r) => [r, parseRun(r).toISOString().replace("T", " ").slice(0, 13) + " UTC"]));
    if (runs.length === 0) {
      setStatus("Brak kompletnych startów modelu.", "error");
      return;
    }
  } catch (error) {
    setStatus(error.message, "error");
    return;
  }
  onProductChange();
}

function onProductChange() {
  const kind = $("product").value;
  $("member-row").hidden = kind !== "member";
  $("threshold-row").hidden = !kind.startsWith("prob");
  $("threshold-unit").textContent = `[${state.variables.get($("variable").value)?.unit ?? ""}]`;
  refresh();
}

let playTimer = null;
function togglePlay() {
  if (playTimer) {
    clearInterval(playTimer);
    playTimer = null;
    $("play").textContent = "▶";
    return;
  }
  $("play").textContent = "❚❚";
  playTimer = setInterval(() => {
    const slider = $("step");
    slider.value = (Number(slider.value) + 1) % (Number(slider.max) + 1);
    refresh();
  }, 2000);
}

async function init() {
  const [datasets, variables] = await Promise.all([api("/datasets"), api("/variables")]);
  state.datasets = datasets;
  variables.forEach((v) => state.variables.set(v.id, v));
  fillSelect($("dataset"), datasets.map((d) => [d.id, d.name]));

  $("dataset").addEventListener("change", onDatasetChange);
  $("run").addEventListener("change", refresh);
  $("variable").addEventListener("change", onProductChange);
  $("product").addEventListener("change", onProductChange);
  $("member").addEventListener("change", refresh);
  $("threshold").addEventListener("change", refresh);
  $("step").addEventListener("input", updateStepLabel);
  $("step").addEventListener("change", refresh);
  $("opacity").addEventListener("input", (e) => overlay.setOpacity(Number(e.target.value)));
  $("play").addEventListener("click", togglePlay);
  map.on("moveend", updateLinks);

  await onDatasetChange();
}

init().catch((error) => setStatus(error.message, "error"));
