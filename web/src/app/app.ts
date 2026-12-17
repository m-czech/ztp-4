import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { runLabel } from './forecast/forecast-math';
import { ForecastState } from './forecast/forecast-state';
import { LegendView } from './legend/legend';
import { ForecastMap, MapViewport } from './map/forecast-map';
import { ControlPanel } from './panel/control-panel';
import { TimeBar } from './timebar/time-bar';

@Component({
  selector: 'app-root',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    MatSidenavModule,
    MatToolbarModule,
    MatTooltipModule,
    ForecastMap,
    ControlPanel,
    TimeBar,
    LegendView,
  ],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly state = inject(ForecastState);
  protected readonly viewport = signal<MapViewport>({ bbox: '', width: 1024 });

  protected readonly subtitle = computed(() => {
    const dataset = this.state.dataset();
    const run = this.state.run();
    return dataset && run ? `${dataset.name} · start ${runLabel(run)}` : (dataset?.name ?? '');
  });

  protected readonly pngLink = computed(() => {
    const { bbox, width } = this.viewport();
    return this.state.url('/map.png', { bbox, width: Math.min(width, 4096), graticule: 10 });
  });
  protected readonly jsonLink = computed(() => this.state.url('', { bbox: this.viewport().bbox, stride: 4 }));

  constructor() {
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
    this.state.init();
  }
}
