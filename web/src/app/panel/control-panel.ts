import { Component, computed, inject, input } from '@angular/core';
import { PRODUCT_KINDS, ProductKind } from '../api/models';
import { runLabel } from '../forecast/forecast-math';
import { ForecastState } from '../forecast/forecast-state';

/** Panel wyboru pola: model, start, zmienna, produkt wiązki, przezroczystość i odnośniki. */
@Component({
  selector: 'app-control-panel',
  templateUrl: './control-panel.html',
  styleUrl: './control-panel.css',
})
export class ControlPanel {
  protected readonly state = inject(ForecastState);
  protected readonly products = PRODUCT_KINDS;
  protected readonly runLabel = runLabel;

  /** Widoczny obszar mapy ("w,s,e,n") i jej szerokość w pikselach – do odnośników PNG/JSON. */
  readonly bbox = input('');
  readonly width = input(1024);

  protected readonly pngLink = computed(() =>
    this.state.url('/map.png', { bbox: this.bbox(), width: Math.min(this.width(), 4096), graticule: 10 }),
  );
  protected readonly jsonLink = computed(() => this.state.url('', { bbox: this.bbox(), stride: 4 }));

  protected onProduct(kind: string): void {
    this.state.productKind.set(kind as ProductKind);
  }

  protected onThreshold(value: string): void {
    this.state.threshold.set(Number(value) || 0);
  }
}
