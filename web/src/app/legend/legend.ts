import { Component, computed, inject } from '@angular/core';
import { legendScale } from '../forecast/forecast-math';
import { ForecastState } from '../forecast/forecast-state';

/** Skala barw bieżącej warstwy (progi z /api/variables/{id}/legend). */
@Component({
  selector: 'app-legend',
  template: `
    @if (state.legend(); as legend) {
      <div class="title">
        <span>{{ state.variable()?.name }}</span>
        <span class="unit">{{ legend.unit }}</span>
      </div>
      @if (state.productLabel(); as product) {
        <div class="product">{{ product }}</div>
      }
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
      right: 16px;
      bottom: 96px;
      padding: 12px 16px 8px;
      width: 280px;
    }
    :host:empty {
      display: none;
    }
    .title {
      display: flex;
      justify-content: space-between;
      font: var(--mat-sys-title-small);
    }
    .unit {
      color: var(--mat-sys-primary);
    }
    .product {
      font: var(--mat-sys-label-medium);
      color: var(--mat-sys-tertiary);
    }
    /* Szachownica pod gradientem pokazuje przezroczystość niskich wartości. */
    .bar {
      position: relative;
      height: 10px;
      margin-top: 8px;
      border-radius: var(--mat-sys-corner-full);
      overflow: hidden;
      background-image:
        linear-gradient(45deg, #555 25%, transparent 25%, transparent 75%, #555 75%),
        linear-gradient(45deg, #555 25%, transparent 25%, transparent 75%, #555 75%);
      background-size: 8px 8px;
      background-position: 0 0, 4px 4px;
    }
    .bar > div {
      position: absolute;
      inset: 0;
    }
    .ticks {
      position: relative;
      height: 18px;
      font: var(--mat-sys-label-small);
      color: var(--mat-sys-on-surface-variant);
    }
    .ticks span {
      position: absolute;
      transform: translateX(-50%);
      top: 3px;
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
