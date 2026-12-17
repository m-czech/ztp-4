// Kontrakty REST API (Weather.Api/Contracts.cs). Brak danych (NaN) przychodzi jako null.

export interface Variable {
  id: string;
  name: string;
  unit: string;
  derived: boolean;
}

export interface Dataset {
  id: string;
  name: string;
  model: string;
  provider: string;
  resolutionDegrees: number;
  isEnsemble: boolean;
  members: number[];
  cycleHours: number[];
  steps: number[];
  variables: string[];
}

export interface Runs {
  dataset: string;
  runs: string[];
}

export interface FieldHeader {
  dataset: string;
  run: string;
  step: number;
  validTime: string;
  variable: string;
  product: string;
  productName: string;
  unit: string;
}

export interface EnsembleSummary {
  min: number | null;
  mean: number | null;
  max: number | null;
  spread: number | null;
}

export interface PointForecast {
  field: FieldHeader;
  lat: number;
  lon: number;
  value: number | null;
  members: { member: number; value: number | null }[];
  ensemble: EnsembleSummary | null;
}

export interface ColorStop {
  value: number;
  color: string;
}

export interface Legend {
  variable: string;
  product: string;
  unit: string;
  stops: ColorStop[];
}

/** Jednoznacznie wskazuje pole prognostyczne (ścieżka API + produkt wiązki). */
export interface FieldSelection {
  dataset: string;
  run: string;
  step: number;
  variable: string;
  /** Pusty dla modeli deterministycznych. */
  product: string;
}

export const PRODUCT_KINDS = [
  { id: 'member', label: 'Pojedynczy członek', short: 'Członek' },
  { id: 'mean', label: 'Średnia', short: 'Średnia' },
  { id: 'spread', label: 'Rozrzut (odch. std.)', short: 'Rozrzut' },
  { id: 'min', label: 'Minimum', short: 'Min' },
  { id: 'max', label: 'Maksimum', short: 'Max' },
  { id: 'prob-above', label: 'Prawdopodobieństwo > próg', short: 'P(> próg)' },
  { id: 'prob-below', label: 'Prawdopodobieństwo < próg', short: 'P(< próg)' },
] as const;

export type ProductKind = (typeof PRODUCT_KINDS)[number]['id'];
