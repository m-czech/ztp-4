import { FieldSelection } from '../api/models';
import { fieldUrl, legendScale, legendUrl, parseRun, productId, runLabel, viewBox, wrapLongitude } from './forecast-math';

describe('forecast-math', () => {
  const selection: FieldSelection = { dataset: 'gefs', run: '2026121700', step: 24, variable: 't2m', product: 'mean' };

  it('parses runs as UTC and rejects other formats', () => {
    expect(parseRun('2026121712')?.toISOString()).toBe('2026-12-17T12:00:00.000Z');
    expect(parseRun('latest')).toBeNull();
    expect(runLabel('2026121706')).toBe('2026-12-17 06 UTC');
  });

  it('builds API product ids', () => {
    expect(productId(false, 'mean', 0, 0)).toBe('');
    expect(productId(true, 'member', 7, 0)).toBe('member-7');
    expect(productId(true, 'spread', 0, 0)).toBe('spread');
    expect(productId(true, 'prob-above', 0, 2.5)).toBe('prob-above-2.5');
    expect(productId(true, 'prob-below', 0, Number.NaN)).toBe('prob-below-0');
  });

  it('builds field urls and keeps tile placeholders', () => {
    expect(fieldUrl(selection, '/tiles/{z}/{x}/{y}.png')).toBe(
      '/api/datasets/gefs/runs/2026121700/steps/24/t2m/tiles/{z}/{x}/{y}.png?product=mean',
    );
    expect(fieldUrl({ ...selection, product: '' }, '/map.png', { width: 800 })).toBe(
      '/api/datasets/gefs/runs/2026121700/steps/24/t2m/map.png?width=800',
    );
    expect(legendUrl('tp', '')).toBe('/api/variables/tp/legend');
  });

  it('wraps longitudes and clamps the view box to Mercator', () => {
    expect(wrapLongitude(190)).toBe(-170);
    expect(wrapLongitude(-540)).toBe(-180);
    expect(viewBox(-200, -89, 400, 89)).toBe('-200.00,-85.00,160.00,85.00');
  });

  it('positions legend stops and thins out crowded ticks', () => {
    const scale = legendScale([
      { value: 0, color: '#000' },
      { value: 10, color: '#fff' },
    ]);
    expect(scale.gradient).toBe('linear-gradient(to right, #000 0.0%, #fff 100.0%)');
    expect(scale.ticks.map((t) => t.percent)).toEqual([0, 100]);

    const many = Array.from({ length: 10 }, (_, i) => ({ value: i, color: '#000' }));
    expect(legendScale(many).ticks.map((t) => t.value)).toEqual([0, 2, 4, 6, 8, 9]);
  });
});
