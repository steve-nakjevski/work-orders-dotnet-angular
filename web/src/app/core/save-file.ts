/** Some browsers start the download a moment after the click and lose the file when its address is gone by then. */
const KEEP_ADDRESS_MS = 60_000;

/** Hands a file that came from the API to the browser, which saves it like any download. */
export function saveFile(content: Blob, name: string): void {
  const address = URL.createObjectURL(content);
  const link = document.createElement('a');
  link.href = address;
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(address), KEEP_ADDRESS_MS);
}
