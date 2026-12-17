import { Component, inject } from '@angular/core';
import { MatChipListboxChange, MatChipsModule } from '@angular/material/chips';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSliderModule } from '@angular/material/slider';
import { PRODUCT_KINDS, ProductKind } from '../api/models';
import { runLabel } from '../forecast/forecast-math';
import { ForecastState } from '../forecast/forecast-state';

/** Panel boczny: wybór pola (model, start, zmienna, produkt wiązki) i wygląd mapy. */
@Component({
  selector: 'app-control-panel',
  imports: [
    MatChipsModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatSliderModule,
  ],
  templateUrl: './control-panel.html',
  styleUrl: './control-panel.css',
})
export class ControlPanel {
  protected readonly state = inject(ForecastState);
  protected readonly products = PRODUCT_KINDS;
  protected readonly runLabel = runLabel;
  protected readonly percent = (value: number) => `${Math.round(value * 100)}%`;

  protected onProduct(event: MatChipListboxChange): void {
    // Ponowne kliknięcie zaznaczonego chipa odznacza go – produkt musi jednak być zawsze wybrany.
    if (event.value) this.state.productKind.set(event.value as ProductKind);
    else event.source.value = this.state.productKind();
  }

  protected onThreshold(value: string): void {
    this.state.threshold.set(Number(value) || 0);
  }
}
