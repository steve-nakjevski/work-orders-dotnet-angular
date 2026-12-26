// Runs before the first paint, so a page with a saved theme never starts in the other one.
// The app reads the same key in src/app/core/theme.ts.
try {
  const theme = localStorage.getItem('theme');
  if (theme === 'light' || theme === 'dark') {
    document.documentElement.dataset.theme = theme;
  }
} catch {
  // The browser blocks the storage. The page follows the system.
}
