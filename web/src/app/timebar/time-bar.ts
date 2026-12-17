import { Component, DestroyRef, computed, inject, linkedSignal, signal } from '@angular/core';
import { stepLabel } from '../forecast/forecast-math';
import { ForecastState } from '../forecast/forecast-state';

const PLAY_INTERVAL_MS = 2000;

/** Suwak kroku prognozy z animacją. Etykieta podąża za suwakiem, pole zmienia się po jego puszczeniu. */
@Component({
  selector: 'app-time-bar',
  template: `
    <button type="button" [title]="playing() ? 'Zatrzymaj' : 'Odtwarzaj'" (click)="togglePlay()">
      {{ playing() ? '❚❚' : '▶' }}
    </button>
    <input
      type="range"
      min="0"
      [max]="state.steps().length - 1"
      [value]="preview()"
      (input)="preview.set(+$any($event.target).value)"
      (change)="state.stepIndex.set(preview())"
    />
    <output>{{ label() }}</output>
  `,
  styles: `
    :host {
      left: 50%;
      bottom: 18px;
      transform: translateX(-50%);
      width: min(720px, calc(100% - 40px));
      padding: 8px 12px;
      display: flex;
      align-items: center;
      gap: 10px;
    }
    input {
      flex: 1;
    }
    output {
      min-width: 190px;
      text-align: right;
      font-variant-numeric: tabular-nums;
    }
    button {
      border: none;
      background: var(--accent);
      color: #fff;
      border-radius: 50%;
      width: 30px;
      height: 30px;
      cursor: pointer;
    }
  `,
})
export class TimeBar {
  protected readonly state = inject(ForecastState);
  protected readonly preview = linkedSignal(() => this.state.stepIndex());
  protected readonly label = computed(() => stepLabel(this.state.run(), this.state.steps()[this.preview()] ?? 0));
  protected readonly playing = signal(false);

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
