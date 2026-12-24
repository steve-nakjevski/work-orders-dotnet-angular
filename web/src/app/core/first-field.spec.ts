import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FirstField } from './first-field';

@Component({
  imports: [FirstField],
  template: `
    <input aria-label="Customer" [appFirstField]="!fixedCustomer()" />
    <input aria-label="Title" [appFirstField]="fixedCustomer()" />
  `,
})
class FormPage {
  readonly fixedCustomer = signal(false);
}

describe('FirstField', () => {
  let fixture: ComponentFixture<FormPage>;

  async function show(fixedCustomer: boolean): Promise<void> {
    fixture = TestBed.createComponent(FormPage);
    fixture.componentInstance.fixedCustomer.set(fixedCustomer);
    document.body.appendChild(fixture.nativeElement);
    await fixture.whenStable();
  }

  afterEach(() => fixture.nativeElement.remove());

  it('gives the focus to its field when the form shows', async () => {
    await show(false);

    expect(document.activeElement?.getAttribute('aria-label')).toBe('Customer');
  });

  it('leaves a field alone that is not the first one this time', async () => {
    await show(true);

    expect(document.activeElement?.getAttribute('aria-label')).toBe('Title');
  });
});
