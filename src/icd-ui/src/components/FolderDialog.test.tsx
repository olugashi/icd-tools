import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';
import { api } from '../api/client';
import type { Folder } from '../api/types';
import { FolderDialog } from './FolderDialog';

it('keeps a typed path when the first list arrives late, and selects only a path that was opened', async () => {
  HTMLDialogElement.prototype.showModal ??= () => {};
  HTMLDialogElement.prototype.close ??= () => {};
  let answer: (folder: Folder) => void = () => {};
  vi.spyOn(api, 'folders')
    .mockReturnValueOnce(new Promise((resolve) => (answer = resolve)))
    .mockImplementation(async (path) => ({ path: path!, parent: null, folders: [] }));
  const onSelect = vi.fn(async () => {});
  render(<FolderDialog onSelect={onSelect} onClose={() => {}} />);

  await userEvent.type(screen.getByLabelText('Path'), '/code');
  await act(async () => answer({ path: '/home', parent: '/', folders: [] }));
  const select = screen.getByText('Use this folder') as HTMLButtonElement;
  expect(screen.getByLabelText('Path')).toHaveProperty('value', '/code');
  expect(select.disabled).toBe(true);

  await userEvent.click(screen.getByText('Go'));
  await userEvent.click(select);
  expect(onSelect).toHaveBeenCalledWith('/code');
});

it('ignores the error of an older request', async () => {
  let fail: (error: Error) => void = () => {};
  vi.spyOn(api, 'folders')
    .mockReturnValueOnce(new Promise((_, reject) => (fail = reject)))
    .mockImplementation(async (path) => ({ path: path!, parent: null, folders: [] }));
  render(<FolderDialog onSelect={async () => {}} onClose={() => {}} />);

  await userEvent.type(screen.getByLabelText('Path'), '/code');
  await userEvent.click(screen.getByText('Go'));
  await act(async () => fail(new Error('old')));

  expect(screen.queryByRole('alert')).toBeNull();
});
