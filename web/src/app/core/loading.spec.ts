import { TestBed } from '@angular/core/testing';
import { Loading, LoadingShape } from './loading';

describe('Loading', () => {
  async function show(shape: LoadingShape): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(Loading);
    fixture.componentRef.setInput('shape', shape);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('says that the page is loading, for a screen reader', async () => {
    const root = await show('table');

    const status = root.querySelector('[role="status"]');
    expect(status?.textContent).toBe('Loading...');
    expect(status?.classList).toContain('visually-hidden');
  });

  it.each<LoadingShape>(['table', 'cards', 'rows', 'order', 'dashboard', 'form'])(
    'draws the %s as blocks that a screen reader skips',
    async (shape) => {
      const root = await show(shape);

      const blocks = root.querySelector('.blocks');
      expect(blocks?.getAttribute('aria-hidden')).toBe('true');
      expect(blocks?.querySelectorAll('i').length).toBeGreaterThan(0);
      expect(blocks?.textContent.trim()).toBe('');
    },
  );
});
