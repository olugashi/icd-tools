import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it } from 'vitest';
import { savedTheme } from '../theme';
import { ThemeSelect } from './ThemeSelect';

it('applies the chosen colours, keeps the choice, and can follow the system again', async () => {
  render(<ThemeSelect />);
  await userEvent.selectOptions(screen.getByLabelText('Colours'), 'Dark');
  expect(document.documentElement.dataset.theme).toBe('dark');
  expect(savedTheme()).toBe('dark');

  await userEvent.selectOptions(screen.getByLabelText('Colours'), 'System colours');
  expect(document.documentElement.dataset.theme).toBeUndefined();
  expect(savedTheme()).toBe('system');
});
