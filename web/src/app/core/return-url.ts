/**
 * The address to open after login. It comes from the URL, so anyone can write it into a link.
 * Only a path inside this app is accepted. Everything else becomes the start page.
 */
export function safeReturnUrl(value: string | null | undefined): string {
  const insideTheApp =
    !!value && value.startsWith('/') && !value.startsWith('//') && !value.includes('\\');

  return insideTheApp && !/^\/login([/?#]|$)/.test(value) ? value : '/';
}
