import { useState } from 'react';
import { t } from '../texts';
import { chooseTheme, savedTheme, type Theme, themes } from '../theme';

/** Chooses light or dark colours, or follows the operating system. */
export function ThemeSelect() {
  const [theme, setTheme] = useState(() => (document.documentElement.dataset.theme as Theme | undefined) ?? savedTheme());
  return (
    <select
      className="theme" aria-label={t('theme.label')} value={theme}
      onChange={(event) => {
        const next = event.target.value as Theme;
        setTheme(next);
        chooseTheme(next);
      }}
    >
      {themes.map((name) => (
        <option key={name} value={name}>
          {t(`theme.${name}`)}
        </option>
      ))}
    </select>
  );
}
