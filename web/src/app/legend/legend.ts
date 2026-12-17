import { Component, computed, inject } from '@angular/core';
import { legendScale } from '../forecast/forecast-math';
import { ForecastState } from '../forecast/forecast-state';

/** Skala barw bieżącej warstwy (progi z /api/variables/{id}/legend). */
@Component({
  selector: 'app-legend',
  template: `
    @if (state.legend(); as legend) {
      <div class="title">
        {{ state.variable()?.name }}{{ state.productLabel() ? ' – ' + state.productLabel() : '' }} [{{ legend.unit }}]
      </div>
      <div class="bar"><div [style.background]="scale()!.gradient"></div></div>
      <div class="ticks">
        @for (tick of scale()!.ticks; track tick.value) {
          <span [style.left.%]="tick.percent">{{ tick.value }}</span>
        }
      </div>
    }
  `,
  styles: `
    :host {
      right: 12px;
      bottom: 80px;
      padding: 8px 10px;
      width: 260px;
    }
    :host:empty {
      display: none;
    }
    .title {
      font-size: 12px;
      color: var(--muted);
      margin-bottom: 4px;
    }
    /* Szachownica pod gradientem pokazuje przezroczystość niskich wartości. */
    .bar {
      position: relative;
      height: 12px;
      border-radius: 3px;
      border: 1px solid #c4ccd4;
      background-image:
        linear-gradient(45deg, #ddd 25%, transparent 25%, transparent 75%, #ddd 75%),
        linear-gradient(45deg, #ddd 25%, transparent 25%, transparent 75%, #ddd 75%);
      background-size: 8px 8px;
      background-position: 0 0, 4px 4px;
    }
    .bar > div {
      position: absolute;
      inset: 0;
      border-radius: 2px;
    }
    .ticks {
      position: relative;
      height: 16px;
      font-size: 11px;
      color: var(--muted);
    }
    .ticks span {
      position: absolute;
      transform: translateX(-50%);
      top: 2px;
    }
  `,
})
export class LegendView {
  protected readonly state = inject(ForecastState);
  protected readonly scale = computed(() => {
    const legend = this.state.legend();
    return legend ? legendScale(legend.stops) : null;
  });
}
