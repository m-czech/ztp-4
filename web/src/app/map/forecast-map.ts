import {
  ApplicationRef,
  Component,
  DestroyRef,
  ElementRef,
  EnvironmentInjector,
  afterNextRender,
  createComponent,
  effect,
  inject,
  output,
} from '@angular/core';
import * as L from 'leaflet';
import { WeatherApi } from '../api/weather-api';
import { viewBox, wrapLongitude } from '../forecast/forecast-math';
import { ForecastState } from '../forecast/forecast-state';
import { PointForecastView } from './point-forecast';

export interface MapViewport {
  bbox: string;
  width: number;
}

/** Mapa Leaflet z podkładem OpenStreetMap i kafelkami prognozy (Mercator sferyczny, EPSG:3857). */
@Component({
  selector: 'app-forecast-map',
  template: '',
  styles: `
    :host {
      display: block;
      height: 100%;
    }
  `,
})
export class ForecastMap {
  private readonly state = inject(ForecastState);
  private readonly api = inject(WeatherApi);
  private readonly appRef = inject(ApplicationRef);
  private readonly injector = inject(EnvironmentInjector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  /** Widoczny obszar po każdym przesunięciu/przybliżeniu mapy. */
  readonly viewportChange = output<MapViewport>();

  private map?: L.Map;
  private overlay?: L.TileLayer;

  constructor() {
    afterNextRender(() => this.createMap());

    effect(() => {
      const url = this.state.tileUrl();
      this.overlay?.setUrl(url);
    });
    effect(() => {
      const opacity = this.state.opacity();
      this.overlay?.setOpacity(opacity);
    });
    effect(() => this.host.classList.toggle('dark-basemap', this.state.darkBasemap()));

    // Panel boczny zmienia szerokość mapy – Leaflet musi przeliczyć rozmiar.
    const resize = new ResizeObserver(() => this.map?.invalidateSize());
    resize.observe(this.host);
    inject(DestroyRef).onDestroy(() => {
      resize.disconnect();
      this.map?.remove();
    });
  }

  private createMap(): void {
    const map = L.map(this.host, { worldCopyJump: true, minZoom: 2 }).setView([52, 19], 5);
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
      className: 'basemap',
      maxZoom: 12,
      attribution:
        '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> · dane: NOAA NCEP, ECMWF',
    }).addTo(map);
    this.overlay = L.tileLayer(this.state.tileUrl(), {
      opacity: this.state.opacity(),
      maxZoom: 12,
      maxNativeZoom: 8,
    }).addTo(map);

    map.on('moveend', () => this.emitViewport());
    map.on('click', (e: L.LeafletMouseEvent) => this.showPoint(e.latlng));
    this.map = map;
    this.emitViewport();
  }

  private emitViewport(): void {
    const b = this.map!.getBounds();
    this.viewportChange.emit({
      bbox: viewBox(b.getWest(), b.getSouth(), b.getEast(), b.getNorth()),
      width: this.map!.getSize().x,
    });
  }

  /** Dymek z prognozą w punkcie; treść to komponent Angulara osadzony w elemencie Leafleta. */
  private async showPoint(latlng: L.LatLng): Promise<void> {
    const selection = this.state.selection();
    if (!selection) return;
    const popup = L.popup().setLatLng(latlng).setContent('Ładowanie…').openOn(this.map!);

    try {
      const point = await this.api.point(selection, latlng.lat, wrapLongitude(latlng.lng));
      if (!popup.isOpen()) return;
      const view = createComponent(PointForecastView, { environmentInjector: this.injector });
      view.setInput('point', point);
      view.setInput('variableUnit', this.state.variables().get(point.field.variable)?.unit ?? '');
      this.appRef.attachView(view.hostView);
      view.changeDetectorRef.detectChanges();
      popup.setContent(view.location.nativeElement);
      popup.once('remove', () => view.destroy());
    } catch (error) {
      const message = document.createElement('span');
      message.className = 'error';
      message.textContent = error instanceof Error ? error.message : String(error);
      popup.setContent(message);
    }
  }
}
