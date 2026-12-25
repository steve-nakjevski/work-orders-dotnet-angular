import { TestBed } from '@angular/core/testing';
import { initialsOf, TechnicianName } from './technician-name';

describe('initialsOf', () => {
  it('takes the first letters of the first and the last word', () => {
    expect(initialsOf('Nora Falk')).toBe('NF');
    expect(initialsOf('Jan van der Berg')).toBe('JB');
    expect(initialsOf('  timo   berg ')).toBe('TB');
  });

  it('takes one letter of a single word, and nothing of no name', () => {
    expect(initialsOf('Nora')).toBe('N');
    expect(initialsOf('')).toBe('');
  });
});

describe('TechnicianName', () => {
  it('hides the circle from a screen reader and keeps the name', async () => {
    const fixture = TestBed.createComponent(TechnicianName);
    fixture.componentRef.setInput('name', 'Nora Falk');
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;

    const circle = root.querySelector('.initials');
    expect(circle?.textContent).toBe('NF');
    expect(circle?.getAttribute('aria-hidden')).toBe('true');
    expect(root.querySelector('span:not(.initials)')?.textContent).toBe('Nora Falk');
  });
});
