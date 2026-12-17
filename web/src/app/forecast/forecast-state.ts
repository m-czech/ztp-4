import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { WeatherApi } from '../api/weather-api';
import { Dataset, FieldSelection, Legend, PRODUCT_KINDS, ProductKind, Variable } from '../api/models';
import { fieldUrl, productId } from './forecast-math';

export interface Status {
  text: string;
  kind: '' | 'busy' | 'error';
}

/**
 * Stan interfejsu: wybór pola (model, start, krok, zmienna, produkt wiązki) i to, co z niego wynika
 * (adres kafelków, legenda, komunikat). Komponenty tylko czytają sygnały i wywołują metody.
 */
@Injectable({ providedIn: 'root' })
export class ForecastState {
  private readonly api = inject(WeatherApi);

  readonly datasets = signal<Dataset[]>([]);
  readonly variables = signal(new Map<string, Variable>());
  readonly runs = signal<string[]>([]);

  readonly datasetId = signal('');
  readonly run = signal('');
  readonly variableId = signal('');
  readonly stepIndex = signal(0);
  readonly productKind = signal<ProductKind>('member');
  readonly member = signal(0);
  readonly threshold = signal(0);
  readonly opacity = signal(0.7);
  readonly darkBasemap = signal(true);

  readonly status = signal<Status>({ text: '', kind: '' });
  readonly busy = computed(() => this.status().kind === 'busy');
  /** Szablon {z}/{x}/{y} warstwy prognozy; pusty, dopóki pole nie zostanie pobrane. */
  readonly tileUrl = signal('');
  readonly legend = signal<Legend | null>(null);

  readonly dataset = computed(() => this.datasets().find((d) => d.id === this.datasetId()));
  readonly variable = computed(() => this.variables().get(this.variableId()));
  readonly datasetVariables = computed(() =>
    (this.dataset()?.variables ?? []).map((id) => this.variables().get(id)).filter((v) => v !== undefined),
  );
  readonly steps = computed(() => this.dataset()?.steps ?? []);
  readonly isEnsemble = computed(() => this.dataset()?.isEnsemble ?? false);

  readonly selection = computed<FieldSelection | null>(() => {
    const dataset = this.dataset();
    const variable = this.variableId();
    if (!dataset || !this.run() || !variable) return null;
    return {
      dataset: dataset.id,
      run: this.run(),
      step: this.steps()[this.stepIndex()] ?? 0,
      variable,
      product: productId(dataset.isEnsemble, this.productKind(), this.member(), this.threshold()),
    };
  });

  /** Nazwa produktu do legendy (dla członka wiązki zbędna). */
  readonly productLabel = computed(() => {
    const kind = this.productKind();
    return this.isEnsemble() && kind !== 'member' ? PRODUCT_KINDS.find((p) => p.id === kind)!.label : '';
  });

  private loadToken = 0;

  constructor() {
    effect(() => {
      const selection = this.selection();
      untracked(() => this.load(selection));
    });
  }

  async init(): Promise<void> {
    try {
      const [datasets, variables] = await Promise.all([this.api.datasets(), this.api.variables()]);
      this.variables.set(new Map(variables.map((v) => [v.id, v])));
      this.datasets.set(datasets);
      if (datasets.length > 0) await this.selectDataset(datasets[0].id);
    } catch (error) {
      this.setError(error);
    }
  }

  /** Zmienia model, zachowując zmienną, członka i (najbliższy) krok, jeśli nowy model je ma. */
  async selectDataset(id: string): Promise<void> {
    const previousStep = this.steps()[this.stepIndex()] ?? 0;
    this.run.set('');
    this.runs.set([]);
    this.datasetId.set(id);

    const dataset = this.dataset()!;
    if (!dataset.variables.includes(this.variableId())) this.variableId.set(dataset.variables[0] ?? '');
    if (!dataset.members.includes(this.member())) this.member.set(dataset.members[0] ?? 0);
    this.stepIndex.set(Math.max(0, dataset.steps.findIndex((s) => s >= previousStep)));

    this.status.set({ text: 'Wyszukiwanie dostępnych startów modelu…', kind: 'busy' });
    try {
      const { runs } = await this.api.runs(id);
      if (this.datasetId() !== id) return; // w międzyczasie wybrano inny model
      this.runs.set(runs);
      if (runs.length === 0) {
        this.status.set({ text: 'Brak kompletnych startów modelu.', kind: 'error' });
        return;
      }
      this.run.set(runs[0]);
    } catch (error) {
      this.setError(error);
    }
  }

  /** Następny krok prognozy (zapętlony) – animacja. */
  nextStep(): void {
    this.stepIndex.update((i) => (i + 1) % Math.max(1, this.steps().length));
  }

  url(suffix: string, query: Record<string, string | number> = {}): string | null {
    const selection = this.selection();
    return selection ? fieldUrl(selection, suffix, query) : null;
  }

  private async load(selection: FieldSelection | null): Promise<void> {
    const token = ++this.loadToken;
    if (!selection) return;
    const current = () => token === this.loadToken;

    this.status.set({ text: 'Pobieranie i dekodowanie danych…', kind: 'busy' });
    try {
      await this.api.probe(selection);
      if (!current()) return;
      this.tileUrl.set(fieldUrl(selection, '/tiles/{z}/{x}/{y}.png'));
      this.status.set({ text: '', kind: '' });
      const legend = await this.api.legend(selection.variable, selection.product);
      if (current()) this.legend.set(legend);
    } catch (error) {
      if (!current()) return;
      this.tileUrl.set('');
      this.setError(error);
    }
  }

  private setError(error: unknown): void {
    this.status.set({ text: error instanceof Error ? error.message : String(error), kind: 'error' });
  }
}
