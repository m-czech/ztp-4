import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { fieldUrl, legendUrl } from '../forecast/forecast-math';
import { Dataset, FieldSelection, Legend, PointForecast, Runs, Variable } from './models';

/** Klient REST API prognoz; błędy zamienia na komunikaty z ProblemDetails. */
@Injectable({ providedIn: 'root' })
export class WeatherApi {
  private readonly http = inject(HttpClient);

  datasets(): Promise<Dataset[]> {
    return this.get('/api/datasets');
  }

  variables(): Promise<Variable[]> {
    return this.get('/api/variables');
  }

  runs(dataset: string): Promise<Runs> {
    return this.get(`/api/datasets/${dataset}/runs`);
  }

  legend(variable: string, product: string): Promise<Legend> {
    return this.get(legendUrl(variable, product));
  }

  point(selection: FieldSelection, lat: number, lon: number): Promise<PointForecast> {
    return this.get(fieldUrl(selection, '/point', { lat: lat.toFixed(4), lon: lon.toFixed(4) }));
  }

  /** Pobiera kafelek 0/0/0: serwer pobiera i dekoduje dane, a ewentualny błąd (np. brak pola) wychodzi od razu. */
  async probe(selection: FieldSelection): Promise<void> {
    await this.call(this.http.get(fieldUrl(selection, '/tiles/0/0/0.png'), { responseType: 'blob' }));
  }

  private get<T>(url: string): Promise<T> {
    return this.call(this.http.get<T>(url));
  }

  private async call<T>(request: Observable<T>): Promise<T> {
    try {
      return await firstValueFrom(request);
    } catch (error) {
      throw new Error(await problemMessage(error));
    }
  }
}

async function problemMessage(error: unknown): Promise<string> {
  if (!(error instanceof HttpErrorResponse)) return String(error);
  let body: unknown = error.error;
  if (body instanceof Blob) body = await body.text();
  if (typeof body === 'string') {
    try {
      body = JSON.parse(body);
    } catch {
      body = null;
    }
  }
  const problem = (body ?? {}) as { detail?: string; title?: string };
  return problem.detail || problem.title || `Błąd ${error.status} ${error.statusText}`.trim();
}
