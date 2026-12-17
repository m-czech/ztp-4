import { TestBed } from '@angular/core/testing';
import { PointForecast } from '../api/models';
import { PointForecastView } from './point-forecast';

const header = {
  dataset: 'gefs',
  run: '2026121700',
  step: 24,
  validTime: '2026-12-18T00:00:00Z',
  variable: 't2m',
  product: 'prob-below-0',
  productName: 'P(t2m < 0)',
  unit: '%',
};

function render(point: PointForecast): HTMLElement {
  const fixture = TestBed.createComponent(PointForecastView);
  fixture.componentRef.setInput('point', point);
  fixture.componentRef.setInput('variableUnit', '°C');
  fixture.detectChanges();
  return fixture.nativeElement;
}

describe('PointForecastView', () => {
  it('shows the value and ensemble members as dots', () => {
    const el = render({
      field: header,
      lat: 50,
      lon: 20,
      value: 66.7,
      members: [
        { member: 0, value: -1 },
        { member: 1, value: 2 },
        { member: 2, value: null },
      ],
      ensemble: { min: -1, mean: 0.5, max: 2, spread: 1.5 },
    });

    expect(el.querySelector('.value')?.textContent?.trim()).toBe('66.7 %');
    expect(el.querySelectorAll('circle').length).toBe(2);
    expect(el.textContent).toContain('-1.0 / 0.5 / 2.0 °C');
  });

  it('shows a dash for missing data and no ensemble block for deterministic models', () => {
    const el = render({ field: header, lat: 50, lon: 20, value: null, members: [], ensemble: null });

    expect(el.querySelector('.value')?.textContent?.trim()).toBe('– %');
    expect(el.querySelector('svg')).toBeNull();
  });
});
