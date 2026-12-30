import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { ApiError, api } from '../api/client';
import type { Project } from '../api/types';
import { Projects } from './Projects';

const project = { directory: '/icd/radar' } as Project;

beforeEach(() => {
  HTMLDialogElement.prototype.showModal ??= () => {};
  HTMLDialogElement.prototype.close ??= () => {};
  vi.spyOn(api, 'state').mockResolvedValue({ root: null, openProject: null, bufVersion: '1' });
  vi.spyOn(api, 'projects').mockResolvedValue([]);
  vi.spyOn(api, 'folders').mockImplementation(async (path) => ({ path: path ?? '/icd', parent: null, folders: ['/icd/radar'] }));
});
afterEach(() => vi.restoreAllMocks());

it('creates a project in the chosen folder and opens it', async () => {
  const create = vi.spyOn(api, 'create').mockResolvedValue({ path: '/icd/radar' });
  const open = vi.spyOn(api, 'open').mockResolvedValue(project);
  const onOpen = vi.fn();
  render(<Projects onOpen={onOpen} />);

  await userEvent.click(await screen.findByText('New project'));
  await userEvent.type(screen.getByLabelText('Project name'), 'Radar');
  await userEvent.click(screen.getByText('Choose folder'));
  await userEvent.click(await screen.findByText('radar'));
  await userEvent.click(screen.getByText('Use this folder'));
  await userEvent.click(screen.getByText('Create'));

  await waitFor(() => expect(onOpen).toHaveBeenCalledWith(project));
  expect(create).toHaveBeenCalledWith('/icd/radar', 'Radar');
  expect(open).toHaveBeenCalledWith('/icd/radar');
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
