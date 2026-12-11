import { convertToParamMap } from '@angular/router';
import { activeCount, dayString, localDayStart, readFilter, toApiParams } from './filters';

describe('readFilter', () => {
  it('keeps known keys with a value and drops the rest', () => {
    const filter = readFilter(
      convertToParamMap({ carrier: 'UPS', q: '  1Z  ', status: '', other: 'x' }),
    );
    expect(filter).toEqual({ carrier: 'UPS', q: '1Z' });
  });
});

describe('localDayStart', () => {
  it('is midnight of that day in the local time zone', () => {
    expect(new Date(localDayStart('2026-12-05')!)).toEqual(new Date(2026, 11, 5));
  });

  it('rolls over month ends when days are added', () => {
    expect(new Date(localDayStart('2026-12-31', 1)!)).toEqual(new Date(2027, 0, 1));
  });

  it('refuses anything that is not a day', () => {
    expect(localDayStart('yesterday')).toBeUndefined();
    expect(localDayStart('2026-1-5')).toBeUndefined();
  });
});

describe('toApiParams', () => {
  it('sends the day after `to`, because the API treats it as exclusive', () => {
    const params = toApiParams({ from: '2026-12-01', to: '2026-12-05' });
    expect(new Date(params['from'])).toEqual(new Date(2026, 11, 1));
    expect(new Date(params['to'])).toEqual(new Date(2026, 11, 6));
  });

  it('adds paging only when a page size is given', () => {
    expect(toApiParams({ carrier: 'UPS' })).toEqual({ carrier: 'UPS' });
    expect(toApiParams({ carrier: 'UPS', page: '3' }, 25)).toEqual({
      carrier: 'UPS',
      page: '3',
      pageSize: '25',
    });
  });

  it('falls back to the first page for a page that is not a positive whole number', () => {
    for (const page of ['0', '-2', 'abc', '1.5'])
      expect(toApiParams({ page }, 25)['page']).toBe('1');
  });

  it('leaves out a date it cannot read', () => {
    expect(toApiParams({ from: 'nope' })).toEqual({});
  });
});

describe('activeCount', () => {
  it('does not count the page or the order as filters', () => {
    expect(activeCount({ q: 'a', carrier: 'UPS', page: '2', sort: 'Oldest' })).toBe(2);
  });
});

describe('dayString', () => {
  it('pads month and day', () => {
    expect(dayString(new Date(2026, 0, 5))).toBe('2026-01-05');
  });
});
