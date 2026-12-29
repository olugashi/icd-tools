import { act, fireEvent, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { ApiError, api } from '../api/client';
import type { Check, Draft, Issue, Project } from '../api/types';
import { emptyInfo, newField, newMessage, newModule } from '../model/draft';
import { Editor } from './Editor';

const start: Draft = {
  name: 'Example',
  modules: [
    { ...newModule('nav'), messages: [{ ...newMessage('Report', emptyInfo), fields: [newField({ name: 'speed', number: 1 })] }] },
  ],
};

const checked = (draft: Draft, errors: Issue[] = []): Check => ({
  draft, errors, warnings: [], previews: { 'proto/nav/v1/nav.proto': `file of ${draft.modules[0]?.comment}` }, changes: [], suggestedVersion: '1.0.0',
});

const project = (draft: Draft, revision: string): Project => ({
  directory: '/p', version: '1.0.0', revision, published: null, loadWarnings: [],
  git: {
    result: 'ok', branch: 'main', ahead: 0, behind: 0, lastFetch: null, changed: [], conflicts: [], error: null, decision: 'open',
  },
  check: checked(draft),
});

const changedOnDisk = () => new ApiError([{ code: 'project.changed_on_disk', location: '', parameters: [] }]);
const describeModule = async (text: string) => {
  await userEvent.clear(screen.getByLabelText('Description'));
  await userEvent.type(screen.getByLabelText('Description'), text);
};
const saveButton = () => screen.getByRole('button', { name: 'Save' }) as HTMLButtonElement;

beforeEach(() => {
  vi.spyOn(api, 'check').mockImplementation(async (draft) => checked(draft));
});
afterEach(() => vi.restoreAllMocks());

it('accepts the text of the current field with Ctrl+S, and saves it after the check', async () => {
  const save = vi.spyOn(api, 'save').mockImplementation(async (draft) => project(draft, 'r2'));
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('New');
  await userEvent.keyboard('{Control>}s{/Control}');

  await vi.waitFor(() => expect(save).toHaveBeenCalledOnce());
  expect(save.mock.calls[0]![0].modules[0]!.comment).toBe('New');
  expect(save.mock.calls[0]![1]).toBe('r1');
  await screen.findByText('Saved');
  expect(saveButton().disabled).toBe(true);
});

it('shows the problems instead of saving a draft with an error', async () => {
  const save = vi.spyOn(api, 'save');
  vi.spyOn(api, 'check').mockImplementation(async (draft) => checked(draft, [{ code: 'name.required', location: 'modules/0/messages/0/name', parameters: [] }]));
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('New');
  await userEvent.keyboard('{Control>}s{/Control}');

  await screen.findByText('Must be fixed before saving');
  expect(screen.getByRole('tab', { name: /Problems/ }).getAttribute('aria-selected')).toBe('true');
  expect(save).not.toHaveBeenCalled();
});

it('saves over a change on disk only when the user decides so', async () => {
  const disk = { ...start, modules: [{ ...start.modules[0]!, comment: 'Disk' }] };
  const save = vi.spyOn(api, 'save')
    .mockRejectedValueOnce(changedOnDisk())
    .mockImplementation(async (draft) => project(draft, 'r3'));
  vi.spyOn(api, 'reload').mockResolvedValue(project(disk, 'r2'));
  vi.spyOn(api, 'compare').mockResolvedValue({
    name: 'Example', version: '1.0.0',
    changes: [{ code: 'module.comment', impact: 'documentation', module: 'nav', path: 'nav.v1', before: 'Disk', after: 'Mine' }],
  });
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('Mine');
  await userEvent.tab();
  await vi.waitFor(() => expect(saveButton().disabled).toBe(false));
  await userEvent.click(saveButton());

  await screen.findByText('The files changed on disk');
  expect(save).toHaveBeenCalledOnce();
  await userEvent.click(screen.getByText('Save mine'));
  await screen.findByText('Saved');
  expect(save.mock.lastCall![1]).toBe('r2');
  expect(save.mock.lastCall![0].modules[0]!.comment).toBe('Mine');
});

it('loads the version of the disk when the user decides so', async () => {
  const disk = { ...start, modules: [{ ...start.modules[0]!, comment: 'Disk' }] };
  vi.spyOn(api, 'save').mockRejectedValue(changedOnDisk());
  vi.spyOn(api, 'reload').mockResolvedValue(project(disk, 'r2'));
  vi.spyOn(api, 'compare').mockResolvedValue({ name: 'Example', version: '1.0.0', changes: [] });
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('Mine');
  await userEvent.tab();
  await vi.waitFor(() => expect(saveButton().disabled).toBe(false));
  await userEvent.click(saveButton());
  await userEvent.click(await screen.findByText('Load from disk'));

  expect(screen.getByLabelText('Description')).toHaveProperty('value', 'Disk');
  expect(screen.getByText('Saved')).toBeTruthy();
});

it('undoes and redoes with the keyboard, but leaves undo inside a cell to the browser', async () => {
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('New');
  fireEvent.keyDown(document.activeElement!, { key: 'z', ctrlKey: true });
  expect(screen.getByLabelText('Description')).toHaveProperty('value', 'New');

  await userEvent.tab();
  await act(async () => void fireEvent.keyDown(document.activeElement!, { key: 'z', ctrlKey: true }));
  expect(screen.getByLabelText('Description')).toHaveProperty('value', '');
  await act(async () => void fireEvent.keyDown(document.activeElement!, { key: 'y', ctrlKey: true }));
  expect(screen.getByLabelText('Description')).toHaveProperty('value', 'New');
});

it('adds an element with a free name and selects it, and names what uses an element before it is deleted', async () => {
  const used: Draft = {
    ...start,
    modules: [{
      ...start.modules[0]!,
      messages: [newMessage('NewStructure'), { ...newMessage('Report', emptyInfo), fields: [newField({ name: 'part', type: 'nav.v1.NewStructure' })] }],
    }],
  };
  render(<Editor initial={project(used, 'r1')} onClose={() => {}} />);
  await userEvent.click(screen.getByText('Add structure'));
  expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('NewStructure2');

  await userEvent.click(screen.getByRole('button', { name: 'NewStructure' }));
  await userEvent.click(screen.getByText('Delete'));
  expect(screen.getByText('Delete nav.v1.NewStructure?')).toBeTruthy();
  expect(screen.getAllByText('nav.v1.Report.part').length).toBeGreaterThan(1);
  await userEvent.click(screen.getAllByText('Delete').at(-1)!);
  expect(screen.queryByRole('button', { name: 'NewStructure' })).toBeNull();
});

it('asks before it closes a project with unsaved changes', async () => {
  vi.spyOn(api, 'close').mockResolvedValue(undefined);
  const onClose = vi.fn();
  render(<Editor initial={project(start, 'r1')} onClose={onClose} />);
  await describeModule('New');
  await userEvent.tab();
  await userEvent.click(screen.getByText('Close project'));
  expect(onClose).not.toHaveBeenCalled();
  await userEvent.click(screen.getByText('Close without saving'));
  await vi.waitFor(() => expect(onClose).toHaveBeenCalledOnce());
});

it('refuses a module name that is not valid or already used', async () => {
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await userEvent.click(screen.getByText('Add module'));
  const name = within(screen.getByRole('dialog')).getByLabelText('Module name');
  await userEvent.type(name, 'Nav');
  await userEvent.click(screen.getByText('Create'));
  expect(screen.getByRole('alert').textContent).toContain('not a valid module name');
  await userEvent.clear(name);
  await userEvent.type(name, 'nav');
  await userEvent.click(screen.getByText('Create'));
  expect(screen.getByRole('alert').textContent).toContain('already used');
  await userEvent.clear(name);
  await userEvent.type(name, 'radio');
  await userEvent.click(screen.getByText('Create'));
  expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('radio');
});
