import { Component, inject, signal } from '@angular/core';
import { ForecastState } from './forecast/forecast-state';
import { LegendView } from './legend/legend';
import { ForecastMap, MapViewport } from './map/forecast-map';
import { ControlPanel } from './panel/control-panel';
import { TimeBar } from './timebar/time-bar';

@Component({
  selector: 'app-root',
  imports: [ForecastMap, ControlPanel, TimeBar, LegendView],
  template: `
    <app-forecast-map (viewportChange)="viewport.set($event)" />
    <app-control-panel class="floating" [bbox]="viewport().bbox" [width]="viewport().width" />
    <app-time-bar class="floating" />
    <app-legend class="floating" />
  `,
})
export class App {
  protected readonly viewport = signal<MapViewport>({ bbox: '', width: 1024 });

  constructor() {
    inject(ForecastState).init();
  }
}
