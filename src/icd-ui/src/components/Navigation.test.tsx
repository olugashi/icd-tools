import { fireEvent, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { api } from '../api/client';
import type { Draft, Project } from '../api/types';
import { emptyInfo, newEnum, newField, newMessage, newModule } from '../model/draft';
import { Editor } from './Editor';

const value = (name: string, number: number) => ({ name, number, comment: '', deprecated: false });
const draft: Draft = {
  name: 'Example',
  modules: [
    {
      ...newModule('nav'),
      messages: [{
        ...newMessage('Report', emptyInfo),
        fields: [
          newField({ name: 'speed', number: 1, unit: 'm/s' }),
          newField({ name: 'place', number: 2, type: 'common.v1.Position' }),
          newField({ name: 'wrong', number: 3, type: 'Missing' }),
        ],
      }],
    },
    {
      ...newModule('common'),
      messages: [{
        ...newMessage('Position'),
        fields: [
          newField({ name: 'latitude', number: 1, unit: 'deg' }),
          newField({ name: 'fix', number: 2, type: 'common.v1.Fix' }),
          newField({ name: 'previous', number: 3, type: 'common.v1.Position' }),
        ],
      }],
      enums: [{ ...newEnum('Fix'), values: [value('FIX_NONE', 0), value('FIX_GPS', 1)] }],
    },
  ],
};
const project = {
  directory: '/p', version: '1.0.0', revision: 'r', published: null, loadWarnings: [],
  check: { draft, errors: [], warnings: [], previews: {}, changes: [], suggestedVersion: '1.0.0' },
} as Project;

const show = () => render(<Editor initial={project} onClose={() => {}} />);
const tree = () => within(screen.getByRole('navigation'));
const panel = () => within(screen.getByRole('tabpanel'));
const typeCell = (row: number) => screen.getByLabelText(`Type, row ${row}`);
const openReport = async () => userEvent.click(tree().getByText('Report'));

beforeEach(() => {
  vi.spyOn(api, 'check').mockResolvedValue(project.check);
});
afterEach(() => vi.restoreAllMocks());

it('opens only the first module, and remembers which modules are open', async () => {
  const { unmount } = show();
  expect(tree().getByText('Report')).toBeTruthy();
  expect(tree().queryByText('Position')).toBeNull();

  await userEvent.click(screen.getByLabelText('Collapse nav'));
  await userEvent.click(screen.getByLabelText('Expand common'));
  unmount();
  show();
  expect(tree().getByText('Position')).toBeTruthy();

  await userEvent.click(screen.getByText('Collapse all'));
  expect(tree().queryByText('Position')).toBeNull();
  await userEvent.click(screen.getByText('Expand all'));
  expect(tree().getByText('Report')).toBeTruthy();
});

it('shows one kind, together with the search', async () => {
  show();
  await userEvent.click(screen.getByLabelText('Expand common'));
  await userEvent.click(tree().getByText('Enums'));
  expect(tree().getByText('Fix')).toBeTruthy();
  expect(tree().queryByText('Position')).toBeNull();
  expect(tree().queryByText('nav')).toBeNull();

  await userEvent.type(screen.getByLabelText('Search'), 'latitude');
  expect(tree().getByText(/Nothing matches/)).toBeTruthy();
  await userEvent.click(tree().getByText('Structures'));
  expect(tree().getByText('Position')).toBeTruthy();
});

it('shows a new item that the filter would hide', async () => {
  show();
  await userEvent.click(tree().getByText('Messages'));
  await userEvent.click(tree().getByText('nav'));
  await userEvent.click(screen.getByText('Add enum'));
  expect(tree().getByText('NewEnum')).toBeTruthy();
});

it('shows what is inside a type with a double click, and stays in the message', async () => {
  show();
  await openReport();
  await userEvent.dblClick(typeCell(2));

  expect(screen.queryByRole('listbox')).toBeNull();
  expect(panel().getByText('latitude')).toBeTruthy();
  expect(panel().getByText(/already shown above/)).toBeTruthy();
  expect(panel().queryByText('FIX_GPS')).toBeNull();
  await userEvent.click(panel().getByText('fix'));
  expect(panel().getByText('FIX_GPS')).toBeTruthy();

  await userEvent.click(typeCell(1));
  expect(panel().getByText(/double is a basic type/)).toBeTruthy();
  await userEvent.click(typeCell(3));
  expect(panel().getByText(/does not exist/)).toBeTruthy();
});

it('shows what is inside a type with the keyboard', async () => {
  show();
  await openReport();
  await userEvent.click(typeCell(2));
  await userEvent.keyboard('{Shift>}{F4}{/Shift}');
  expect(document.activeElement?.textContent).toBe('Open Position');
  await userEvent.keyboard('{ArrowDown}{ArrowRight}');
  expect(panel().getByText('FIX_GPS')).toBeTruthy();
  await userEvent.keyboard('{Escape}');
  expect(document.activeElement).toBe(typeCell(2));
});

it('opens the type and goes back to the same field', async () => {
  show();
  await openReport();
  await userEvent.click(screen.getByLabelText('Show what is inside the type, row 2'));
  await userEvent.click(screen.getByText('Open Position'));
  expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('Position');

  await userEvent.click(screen.getByText('← Back to Report'));
  expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('Report');
  expect(document.activeElement).toBe(typeCell(2));
  expect(screen.queryByText(/Back to/)).toBeNull();
});

it('changes the width of a panel with the keyboard and remembers it', () => {
  const { unmount } = show();
  const width = () => screen.getByLabelText('Resize module list').getAttribute('aria-valuenow');
  fireEvent.keyDown(screen.getByLabelText('Resize module list'), { key: 'ArrowRight' });
  expect(width()).toBe('246');
  unmount();
  show();
  expect(width()).toBe('246');
  fireEvent.doubleClick(screen.getByLabelText('Resize module list'));
  expect(width()).toBe('230');
});
