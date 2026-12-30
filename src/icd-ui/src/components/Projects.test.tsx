import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';
import { api } from '../api/client';
import type { Project } from '../api/types';
import { Projects } from './Projects';

it('opens a new project immediately, without a question about Git', async () => {
  HTMLDialogElement.prototype.showModal ??= () => {};
  HTMLDialogElement.prototype.close ??= () => {};
  const project = { directory: '/icd/radar' } as Project;
  vi.spyOn(api, 'state').mockResolvedValue({ root: '/icd', openProject: null, bufVersion: '1', gitFound: true });
  vi.spyOn(api, 'projects').mockResolvedValue([]);
  vi.spyOn(api, 'create').mockResolvedValue({ path: '/icd/radar' });
  const open = vi.spyOn(api, 'open').mockResolvedValue(project);
  const onOpen = vi.fn();
  render(<Projects onOpen={onOpen} />);

  await userEvent.click(await screen.findByText('New project'));
  await userEvent.type(screen.getByLabelText('Project name'), 'Radar');
  await userEvent.click(screen.getByText('Create'));

  await waitFor(() => expect(onOpen).toHaveBeenCalledWith(project));
  expect(open).toHaveBeenCalledWith('/icd/radar', true);
});
