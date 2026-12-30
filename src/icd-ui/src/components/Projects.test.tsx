import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { ApiError, api } from '../api/client';
import type { Project } from '../api/types';
import { Projects } from './Projects';

const project = { directory: '/icd/bakery' } as Project;

beforeEach(() => {
  HTMLDialogElement.prototype.showModal ??= () => {};
  HTMLDialogElement.prototype.close ??= () => {};
  vi.spyOn(api, 'state').mockResolvedValue({ root: null, openProject: null, bufVersion: '1' });
  vi.spyOn(api, 'projects').mockResolvedValue([]);
  vi.spyOn(api, 'folders').mockImplementation(async (path) => ({ path: path ?? '/icd', parent: null, folders: ['/icd/bakery'] }));
});
afterEach(() => vi.restoreAllMocks());

it('creates a project in the chosen folder and opens it', async () => {
  const create = vi.spyOn(api, 'create').mockResolvedValue({ path: '/icd/bakery' });
  const open = vi.spyOn(api, 'open').mockResolvedValue(project);
  const onOpen = vi.fn();
  render(<Projects onOpen={onOpen} />);

  await userEvent.click(await screen.findByText('New project'));
  await userEvent.type(screen.getByLabelText('Project name'), 'Bakery');
  await userEvent.click(screen.getByText('Choose folder'));
  await userEvent.click(await screen.findByText('bakery'));
  await userEvent.click(screen.getByText('Use this folder'));
  await userEvent.click(screen.getByText('Create'));

  await waitFor(() => expect(onOpen).toHaveBeenCalledWith(project));
  expect(create).toHaveBeenCalledWith('/icd/bakery', 'Bakery');
  expect(open).toHaveBeenCalledWith('/icd/bakery');
});

it('opens the folder of a project, and shows why another folder does not open', async () => {
  vi.spyOn(api, 'open')
    .mockRejectedValueOnce(new ApiError([{ code: 'folder.not_found', location: '', parameters: ['/icd'] }]))
    .mockResolvedValue(project);
  const onOpen = vi.fn();
  render(<Projects onOpen={onOpen} />);

  await userEvent.click(await screen.findByText('Open project'));
  await userEvent.click(await screen.findByText('Use this folder'));
  await screen.findByText(/was not found/);
  await userEvent.click(screen.getByText('Use this folder'));

  await waitFor(() => expect(onOpen).toHaveBeenCalledWith(project));
});

it('removes a project from the list and puts it back', async () => {
  let removed = false;
  vi.spyOn(api, 'state').mockResolvedValue({ root: '/icd', openProject: null, bufVersion: '1' });
  vi.spyOn(api, 'projects').mockImplementation(async () => [
    { directory: '/icd/bakery', folder: 'bakery', name: 'Bakery', version: '1.0.0', modules: 1, errors: [], removed },
  ]);
  const set = vi.spyOn(api, 'setRemoved').mockImplementation(async (_, value) => {
    removed = value;
  });
  render(<Projects onOpen={() => {}} />);

  await userEvent.click(await screen.findByLabelText('Remove from list Bakery'));
  await screen.findByText(/Bakery was removed from the list. Its files were not deleted/);
  expect(set).toHaveBeenCalledWith('/icd/bakery', true);
  expect(screen.queryByLabelText('Open Bakery')).toBeNull();

  await userEvent.click(screen.getByText('Show removed projects (1)'));
  await userEvent.click(screen.getByLabelText('Put back Bakery'));
  await screen.findByLabelText('Remove from list Bakery');
});
