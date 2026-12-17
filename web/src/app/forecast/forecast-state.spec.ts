import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Dataset, Variable } from '../api/models';
import { ForecastState } from './forecast-state';

const variables: Variable[] = [
  { id: 't2m', name: 'Temperatura 2 m', unit: '°C', derived: false },
  { id: 'tp', name: 'Opad', unit: 'mm', derived: false },
];

const dataset = (id: string, isEnsemble: boolean, vars: string[]): Dataset => ({
  id,
  name: id.toUpperCase(),
  model: id,
  provider: 'test',
  resolutionDegrees: 0.5,
  isEnsemble,
  members: isEnsemble ? [0, 1, 2] : [0],
  cycleHours: [0, 12],
  steps: [0, 3, 6],
  variables: vars,
});

describe('ForecastState', () => {
  let state: ForecastState;
  let http: HttpTestingController;

  const settle = () => new Promise((resolve) => setTimeout(resolve));

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    state = TestBed.inject(ForecastState);
    http = TestBed.inject(HttpTestingController);

    const init = state.init();
    http.expectOne('/api/datasets').flush([dataset('gfs', false, ['t2m', 'tp']), dataset('gefs', true, ['t2m'])]);
    http.expectOne('/api/variables').flush(variables);
    await settle();
    http.expectOne('/api/datasets/gfs/runs').flush({ dataset: 'gfs', runs: ['2026121712', '2026121706'] });
    await init;
  });

  afterEach(() => http.verify());

  it('selects the latest run and loads tiles and legend for it', async () => {
    TestBed.tick();
    http.expectOne('/api/datasets/gfs/runs/2026121712/steps/0/t2m/tiles/0/0/0.png').flush(new Blob());
    await settle();
    http.expectOne('/api/variables/t2m/legend').flush({ variable: 't2m', product: '', unit: '°C', stops: [] });
    await settle();

    expect(state.tileUrl()).toBe('/api/datasets/gfs/runs/2026121712/steps/0/t2m/tiles/{z}/{x}/{y}.png');
    expect(state.legend()?.unit).toBe('°C');
    expect(state.status().kind).toBe('');
  });

  it('shows the API problem detail and clears the layer when a field is missing', async () => {
    TestBed.tick();
    http
      .expectOne((r) => r.url.endsWith('/tiles/0/0/0.png'))
      .flush(new Blob([JSON.stringify({ title: 'Not Found', detail: 'Brak pola tp.' })]), {
        status: 404,
        statusText: 'Not Found',
      });
    await settle();
    await settle();

    expect(state.status()).toEqual({ text: 'Brak pola tp.', kind: 'error' });
    expect(state.tileUrl()).toBe('');
  });

  it('keeps the variable and nearest step when switching to an ensemble', async () => {
    TestBed.tick();
    http.expectOne((r) => r.url.endsWith('/tiles/0/0/0.png'));
    state.stepIndex.set(2);

    const switching = state.selectDataset('gefs');
    http.expectOne('/api/datasets/gefs/runs').flush({ dataset: 'gefs', runs: ['2026121700'] });
    await switching;
    TestBed.tick();

    expect(state.variableId()).toBe('t2m');
    expect(state.selection()).toEqual({
      dataset: 'gefs',
      run: '2026121700',
      step: 6,
      variable: 't2m',
      product: 'member-0',
    });
    http.expectOne('/api/datasets/gefs/runs/2026121700/steps/6/t2m/tiles/0/0/0.png?product=member-0');
  });
});
