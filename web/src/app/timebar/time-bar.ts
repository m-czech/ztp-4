import { Component, DestroyRef, computed, inject, linkedSignal, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSliderModule } from '@angular/material/slider';
import { MatTooltipModule } from '@angular/material/tooltip';
import { validTimeLabel } from '../forecast/forecast-math';
import { ForecastState } from '../forecast/forecast-state';

const PLAY_INTERVAL_MS = 2000;

/** Suwak kroku prognozy z animacją. Etykieta podąża za suwakiem, pole zmienia się po jego puszczeniu. */
@Component({
  selector: 'app-time-bar',
  imports: [MatButtonModule, MatIconModule, MatSliderModule, MatTooltipModule],
  template: `
    <button mat-mini-fab (click)="togglePlay()" [matTooltip]="playing() ? 'Zatrzymaj' : 'Animuj kolejne kroki'">
      <mat-icon>{{ playing() ? 'pause' : 'play_arrow' }}</mat-icon>
    </button>
    <mat-slider min="0" [max]="maxIndex()" step="1" discrete [displayWith]="stepAt">
      <input
        matSliderThumb
        [value]="preview()"
        (input)="preview.set(+$any($event.target).value)"
        (change)="state.stepIndex.set(preview())"
      />
    </mat-slider>
    <div class="time">
      <span class="valid">{{ validTime() }}</span>
      <span class="step">+{{ step() }} h od startu</span>
    </div>
  `,
  styles: `
    :host {
      left: 50%;
      bottom: 24px;
      transform: translateX(-50%);
      width: min(760px, calc(100% - 48px));
      padding: 8px 20px 8px 12px;
      display: flex;
      align-items: center;
      gap: 12px;
      border-radius: var(--mat-sys-corner-full);
    }
    mat-slider {
      flex: 1;
    }
    .time {
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      min-width: 150px;
      font-variant-numeric: tabular-nums;
    }
    .valid {
      font: var(--mat-sys-title-small);
    }
    .step {
      font: var(--mat-sys-label-small);
      color: var(--mat-sys-on-surface-variant);
    }
  `,
})
export class TimeBar {
  protected readonly state = inject(ForecastState);
  protected readonly preview = linkedSignal(() => this.state.stepIndex());
  protected readonly maxIndex = computed(() => Math.max(0, this.state.steps().length - 1));
  protected readonly step = computed(() => this.state.steps()[this.preview()] ?? 0);
  protected readonly validTime = computed(() => validTimeLabel(this.state.run(), this.step()));
  protected readonly playing = signal(false);

  /** Opis wartości nad uchwytem suwaka: krok w godzinach, nie indeks. */
  protected readonly stepAt = (index: number) => `+${this.state.steps()[index] ?? 0}h`;

  private timer: ReturnType<typeof setInterval> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearInterval(this.timer));
  }

  protected togglePlay(): void {
    clearInterval(this.timer);
    this.playing.update((p) => !p);
    if (this.playing()) this.timer = setInterval(() => this.state.nextStep(), PLAY_INTERVAL_MS);
  }
}
