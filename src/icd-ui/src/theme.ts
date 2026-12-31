export const themes = ['system', 'light', 'dark'] as const;
export type Theme = (typeof themes)[number];

// The first name of the program, so that an update keeps the choice.
const key = 'icd-tools.theme';

/** The choice of this browser. The browser can refuse access to its storage. */
export function savedTheme(): Theme {
  try {
    return themes.find((theme) => theme === localStorage.getItem(key)) ?? 'system';
  } catch {
    return 'system';
  }
}

/** Without the attribute, the page follows the operating system. */
export function applyTheme(theme: Theme) {
  if (theme === 'system') {
    delete document.documentElement.dataset.theme;
  } else {
    document.documentElement.dataset.theme = theme;
  }
}

export function chooseTheme(theme: Theme) {
  applyTheme(theme);
  try {
    localStorage.setItem(key, theme);
  } catch {
    // The choice then lasts until the page closes.
  }
}
