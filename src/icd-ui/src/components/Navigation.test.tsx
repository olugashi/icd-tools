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
      ...newModule('oven'),
      messages: [{
        ...newMessage('Report', emptyInfo),
        fields: [
          newField({ name: 'temperature', number: 1, unit: '°C' }),
          newField({ name: 'place', number: 2, type: 'common.v1.Dough' }),
          newField({ name: 'wrong', number: 3, type: 'Missing' }),
        ],
      }],
    },
    {
      ...newModule('common'),
      messages: [{
        ...newMessage('Dough'),
        fields: [
          newField({ name: 'core', number: 1, unit: '°C' }),
          newField({ name: 'crust', number: 2, type: 'common.v1.Crust' }),
          newField({ name: 'previous', number: 3, type: 'common.v1.Dough' }),
        ],
      }],
      enums: [{ ...newEnum('Crust'), values: [value('CRUST_SOFT', 0), value('CRUST_DARK', 1)] }],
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
  expect(tree().queryByText('Dough')).toBeNull();

  await userEvent.click(screen.getByLabelText('Collapse oven'));
  await userEvent.click(screen.getByLabelText('Expand common'));
  unmount();
  show();
  expect(tree().getByText('Dough')).toBeTruthy();

  await userEvent.click(screen.getByText('Collapse all'));
  expect(tree().queryByText('Dough')).toBeNull();
  await userEvent.click(screen.getByText('Expand all'));
  expect(tree().getByText('Report')).toBeTruthy();
});

it('shows one kind, together with the search', async () => {
  show();
  await userEvent.click(screen.getByLabelText('Expand common'));
  await userEvent.click(tree().getByText('Enums'));
  expect(tree().getByText('Crust')).toBeTruthy();
  expect(tree().queryByText('Dough')).toBeNull();
  expect(tree().queryByText('oven')).toBeNull();

  await userEvent.type(screen.getByLabelText('Search'), 'core');
  expect(tree().getByText(/Nothing matches/)).toBeTruthy();
  await userEvent.click(tree().getByText('Structures'));
  expect(tree().getByText('Dough')).toBeTruthy();
});

it('shows a new item that the filter would hide', async () => {
  show();
  await userEvent.click(tree().getByText('Messages'));
  await userEvent.click(tree().getByText('oven'));
  await userEvent.click(screen.getByText('Add enum'));
  expect(tree().getByText('NewEnum')).toBeTruthy();
});

it('shows what is inside a type with a double click, and stays in the message', async () => {
  show();
  await openReport();
  await userEvent.dblClick(typeCell(2));

  expect(screen.queryByRole('listbox')).toBeNull();
  expect(panel().getByText('core')).toBeTruthy();
  expect(panel().getByText(/already shown above/)).toBeTruthy();
  expect(panel().queryByText('CRUST_DARK')).toBeNull();
  await userEvent.click(panel().getByText('crust'));
  expect(panel().getByText('CRUST_DARK')).toBeTruthy();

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
  expect(document.activeElement?.textContent).toBe('Open Dough');
  await userEvent.keyboard('{ArrowDown}{ArrowRight}');
  expect(panel().getByText('CRUST_DARK')).toBeTruthy();
  await userEvent.keyboard('{Escape}');
  expect(document.activeElement).toBe(typeCell(2));
});

it('opens the type and goes back to the same field', async () => {
  show();
  await openReport();
  await userEvent.click(screen.getByLabelText('Show what is inside the type, row 2'));
  await userEvent.click(screen.getByText('Open Dough'));
  expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('Dough');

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
