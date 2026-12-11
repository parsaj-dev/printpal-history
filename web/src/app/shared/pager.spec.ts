import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Paged } from '../api/models';
import { Pager } from './pager';

function render(page: Paged<unknown>, noun = 'label'): HTMLElement {
  TestBed.configureTestingModule({ providers: [provideRouter([])] });
  const fixture = TestBed.createComponent(Pager);
  fixture.componentRef.setInput('page', page);
  fixture.componentRef.setInput('noun', noun);
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

describe('Pager', () => {
  it('says which rows are on the page', () => {
    const el = render({
      items: new Array(25),
      page: 2,
      pageSize: 25,
      totalCount: 268,
      totalPages: 11,
    });
    expect(el.querySelector('[data-testid=result-count]')?.textContent).toBe('26–50 of 268 labels');
    expect(el.querySelector('a[rel=prev]')).not.toBeNull();
    expect(el.querySelector('a[rel=next]')).not.toBeNull();
  });

  it('has nowhere to go on a single page', () => {
    const el = render({ items: [{}], page: 1, pageSize: 25, totalCount: 1, totalPages: 1 });
    expect(el.querySelector('[data-testid=result-count]')?.textContent).toBe('1–1 of 1 label');
    expect(el.querySelectorAll('a')).toHaveLength(0);
  });

  it('counts nothing as nothing', () => {
    const el = render({ items: [], page: 1, pageSize: 25, totalCount: 0, totalPages: 0 }, 'job');
    expect(el.querySelector('[data-testid=result-count]')?.textContent).toBe('0 jobs');
    expect(el.textContent).toContain('Page 1 of 1');
  });
});
