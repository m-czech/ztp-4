import { ColorStop, FieldSelection, ProductKind } from '../api/models';

/** Czas startu modelu w formacie API (yyyyMMddHH, UTC). */
export function parseRun(run: string): Date | null {
  const m = /^(\d{4})(\d{2})(\d{2})(\d{2})$/.exec(run);
  return m ? new Date(Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4])) : null;
}

export function runLabel(run: string): string {
  const date = parseRun(run);
  return date ? `${date.toISOString().replace('T', ' ').slice(0, 13)} UTC` : run;
}

/** Czas ważności prognozy (start + krok) w czasie lokalnym przeglądarki. */
export function validTimeLabel(run: string, step: number): string {
  const start = parseRun(run);
  if (!start) return '';
  return new Date(start.getTime() + step * 3_600_000).toLocaleString('pl-PL', {
    weekday: 'short',
    day: '2-digit',
    month: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });
}

/** Identyfikator produktu wiązki rozumiany przez API (pusty dla modeli deterministycznych). */
export function productId(isEnsemble: boolean, kind: ProductKind, member: number, threshold: number): string {
  if (!isEnsemble) return '';
  if (kind === 'member') return `member-${member}`;
  if (kind === 'prob-above' || kind === 'prob-below') return `${kind}-${Number.isFinite(threshold) ? threshold : 0}`;
  return kind;
}

/** Adres zasobu pola, np. fieldUrl(s, '/map.png', { width: 800 }). Znaczniki {z}/{x}/{y} pozostają nienaruszone. */
export function fieldUrl(selection: FieldSelection, suffix = '', query: Record<string, string | number> = {}): string {
  const { dataset, run, step, variable } = selection;
  return withQuery(`/api/datasets/${dataset}/runs/${run}/steps/${step}/${variable}${suffix}`, query, selection.product);
}

export function legendUrl(variable: string, product: string): string {
  return withQuery(`/api/variables/${variable}/legend`, {}, product);
}

function withQuery(path: string, query: Record<string, string | number>, product: string): string {
  const params = new URLSearchParams(Object.entries(query).map(([k, v]) => [k, String(v)]));
  if (product) params.set('product', product);
  const qs = params.toString();
  return qs ? `${path}?${qs}` : path;
}

/** Długość geograficzna sprowadzona do [-180, 180). */
export function wrapLongitude(lon: number): number {
  return ((((lon + 180) % 360) + 360) % 360) - 180;
}

/** Widoczny obszar mapy jako bbox API "w,s,e,n" (najwyżej 360° szerokości, w granicach Mercatora). */
export function viewBox(west: number, south: number, east: number, north: number): string {
  const w = Math.max(west, -540);
  return [w, Math.max(south, -85), Math.min(east, w + 360), Math.min(north, 85)].map((v) => v.toFixed(2)).join(',');
}

export function formatValue(value: number | null | undefined, digits = 1): string {
  return value === null || value === undefined ? '–' : value.toFixed(digits);
}

export interface LegendTick {
  value: number;
  percent: number;
}

/** Gradient CSS i podziałka legendy; przy wielu progach co drugi opis, żeby się nie nakładały. */
export function legendScale(stops: ColorStop[]): { gradient: string; ticks: LegendTick[] } {
  const min = stops[0].value;
  const span = stops[stops.length - 1].value - min || 1;
  const percent = (v: number) => ((v - min) / span) * 100;
  return {
    gradient: `linear-gradient(to right, ${stops.map((s) => `${s.color} ${percent(s.value).toFixed(1)}%`).join(', ')})`,
    ticks: stops
      .filter((_, i) => stops.length <= 7 || i % 2 === 0 || i === stops.length - 1)
      .map((s) => ({ value: s.value, percent: percent(s.value) })),
  };
}
