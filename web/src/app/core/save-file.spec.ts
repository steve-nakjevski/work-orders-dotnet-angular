import { saveFile } from './save-file';

describe('saveFile', () => {
  const file = new Blob(['sheet']);
  let clicked: { name: string; address: string }[];

  beforeEach(() => {
    vi.useFakeTimers();
    clicked = [];
    URL.createObjectURL = vi.fn(() => 'blob:file');
    URL.revokeObjectURL = vi.fn();
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
      this: HTMLAnchorElement,
    ) {
      clicked.push({ name: this.download, address: this.href });
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it('hands the file to the browser under its name', () => {
    saveFile(file, 'work-orders.xlsx');

    expect(URL.createObjectURL).toHaveBeenCalledWith(file);
    expect(clicked).toEqual([{ name: 'work-orders.xlsx', address: 'blob:file' }]);
  });

  it('keeps the address of the file for a while, and frees it then', () => {
    saveFile(file, 'work-orders.xlsx');

    expect(URL.revokeObjectURL).not.toHaveBeenCalled();

    vi.advanceTimersByTime(59_000);
    expect(URL.revokeObjectURL).not.toHaveBeenCalled();

    vi.advanceTimersByTime(1_000);
    expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:file');
  });
});
