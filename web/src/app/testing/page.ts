import { ComponentFixture } from '@angular/core/testing';

/** Small helpers that read and use a page the way a user does: by its text and labels. */
export class Page {
  /** A dialog opens outside the page, so a test names where to look for it. */
  constructor(
    private readonly fixture: ComponentFixture<unknown>,
    private readonly within: () => HTMLElement | null = () => fixture.nativeElement,
  ) {}

  get root(): HTMLElement {
    const root = this.within();
    if (!root) {
      throw new Error('This part of the page is not open');
    }
    return root;
  }

  get isOpen(): boolean {
    return this.within() !== null;
  }

  get text(): string {
    return (this.root.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  input(label: string): HTMLInputElement {
    const labels = Array.from(this.root.querySelectorAll('label'));
    const match = labels.find((item) => item.textContent?.trim() === label);
    const input = match && this.root.querySelector<HTMLInputElement>(`#${match.htmlFor}`);
    if (!input) {
      throw new Error(`No field with the label "${label}"`);
    }
    return input;
  }

  button(name: string): HTMLButtonElement {
    const buttons = Array.from(this.root.querySelectorAll('button'));
    const button = buttons.find((item) => item.textContent?.trim() === name);
    if (!button) {
      throw new Error(`No button "${name}"`);
    }
    return button;
  }

  link(name: string): HTMLAnchorElement {
    const links = Array.from(this.root.querySelectorAll('a'));
    const link = links.find((item) => item.textContent?.trim() === name);
    if (!link) {
      throw new Error(`No link "${name}"`);
    }
    return link;
  }

  /**
   * Leaves a date field the way a browser does when only a part of the date is typed: the value
   * is empty and the browser alone knows that something is there.
   */
  typeHalfDate(label: string): void {
    const input = this.input(label);
    Object.defineProperty(input, 'validity', { value: { badInput: true }, configurable: true });
    input.value = '';
    input.dispatchEvent(new Event('input'));
  }

  /** The browser sees a whole date again. */
  typeDate(label: string, value: string): void {
    Reflect.deleteProperty(this.input(label), 'validity');
    this.enter(label, value);
  }

  alerts(): string[] {
    return Array.from(this.root.querySelectorAll('[role="alert"]')).map(
      (item) => item.textContent?.trim() ?? '',
    );
  }

  /** Puts text in a field without waiting, for a field that starts a request. */
  enter(label: string, value: string): void {
    const input = this.input(label);
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async type(label: string, value: string): Promise<void> {
    this.enter(label, value);
    await this.fixture.whenStable();
  }

  async click(name: string): Promise<void> {
    this.button(name).click();
    await this.fixture.whenStable();
  }
}
