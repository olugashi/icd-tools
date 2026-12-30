import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';
import { ApiError, api } from '../api/client';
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

it('creates a folder in the open one and continues inside it', async () => {
  vi.spyOn(api, 'folders').mockImplementation(async () => ({ path: '/icd', parent: '/', folders: [] }));
  const create = vi.spyOn(api, 'createFolder')
    .mockRejectedValueOnce(new ApiError([{ code: 'folder.exists', location: 'name', parameters: ['code'] }]))
    .mockResolvedValue({ path: '/icd/code2', parent: '/icd', folders: [] });
  const onSelect = vi.fn(async () => {});
  render(<FolderDialog canCreate onSelect={onSelect} onClose={() => {}} />);

  await waitFor(() => expect(screen.getByLabelText('Path')).toHaveProperty('value', '/icd'));
  await userEvent.click(screen.getByText('New folder'));
  await userEvent.type(screen.getByLabelText('Name of the new folder'), 'code{Enter}');
  await screen.findByText(/already exists here/);
  await userEvent.type(screen.getByLabelText('Name of the new folder'), '2{Enter}');
  await waitFor(() => expect(screen.getByLabelText('Path')).toHaveProperty('value', '/icd/code2'));
  await userEvent.click(screen.getByText('Use this folder'));

  expect(create.mock.lastCall).toEqual(['/icd', 'code2']);
  expect(onSelect).toHaveBeenCalledWith('/icd/code2');
});
