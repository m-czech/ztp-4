import { Component, computed, input } from '@angular/core';
import { PointForecast } from '../api/models';
import { formatValue } from '../forecast/forecast-math';

const WIDTH = 220;
const PAD = 8;

/** Zawartość dymka po kliknięciu mapy: wartość w punkcie i rozkład członków wiązki. */
@Component({
  selector: 'app-point-forecast',
  template: `
    @let p = point();
    <h3>{{ p.lat.toFixed(2) }}°, {{ p.lon.toFixed(2) }}° · {{ p.field.productName }}</h3>
    <div class="value">{{ fmt(p.value) }} {{ p.field.unit }}</div>

    @if (p.ensemble; as e) {
      <table>
        <tr>
          <td>Członkowie</td>
          <td>{{ p.members.length }}</td>
        </tr>
        <tr>
          <td>Min / Średnia / Max</td>
          <td>{{ fmt(e.min) }} / {{ fmt(e.mean) }} / {{ fmt(e.max) }} {{ variableUnit() }}</td>
        </tr>
        <tr>
          <td>Rozrzut</td>
          <td>{{ fmt(e.spread) }} {{ variableUnit() }}</td>
        </tr>
      </table>

      <!-- Członkowie wiązki jako kropki na osi wartości, pionowa kreska = średnia. -->
      <svg [attr.width]="width" height="34">
        <line class="axis" [attr.x1]="pad" y1="14" [attr.x2]="width - pad" y2="14" />
        <line class="mean" [attr.x1]="x(e.mean)" y1="5" [attr.x2]="x(e.mean)" y2="23" />
        @for (m of validMembers(); track m.member) {
          <circle [attr.cx]="x(m.value)" cy="14" r="3.5">
            <title>#{{ m.member }}: {{ fmt(m.value) }}</title>
          </circle>
        }
        <text [attr.x]="pad" y="32">{{ fmt(e.min) }}</text>
        <text [attr.x]="width - pad" y="32" text-anchor="end">{{ fmt(e.max) }}</text>
      </svg>
    }
  `,
  styles: `
    h3 {
      margin: 0 0 2px;
      font: var(--mat-sys-label-large);
      color: var(--mat-sys-on-surface-variant);
    }
    .value {
      font: var(--mat-sys-headline-small);
      color: var(--mat-sys-primary);
    }
    table {
      border-collapse: collapse;
      margin-top: 6px;
      font: var(--mat-sys-body-small);
    }
    td {
      padding: 1px 10px 1px 0;
    }
    td:first-child {
      color: var(--mat-sys-on-surface-variant);
    }
    svg {
      display: block;
      margin-top: 8px;
    }
    .axis {
      stroke: var(--mat-sys-outline);
    }
    .mean {
      stroke: var(--mat-sys-tertiary);
      stroke-width: 2;
    }
    circle {
      fill: var(--mat-sys-primary);
      fill-opacity: 0.5;
    }
    text {
      font-size: 10px;
      fill: var(--mat-sys-on-surface-variant);
    }
  `,
})
export class PointForecastView {
  readonly point = input.required<PointForecast>();
  /** Jednostka zmiennej fizycznej – statystyki wiązki są w niej, nie w jednostce produktu (np. %). */
  readonly variableUnit = input('');

  protected readonly width = WIDTH;
  protected readonly pad = PAD;
  protected readonly fmt = formatValue;

  protected readonly validMembers = computed(() =>
    this.point().members.filter((m): m is { member: number; value: number } => m.value !== null),
  );

  protected x(value: number | null): number {
    const e = this.point().ensemble!;
    const min = e.min ?? 0;
    const span = (e.max ?? 0) - min || 1;
    return PAD + (((value ?? min) - min) / span) * (WIDTH - 2 * PAD);
  }
}
