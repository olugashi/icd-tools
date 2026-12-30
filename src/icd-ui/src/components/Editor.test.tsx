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
    { ...newModule('oven'), messages: [{ ...newMessage('Report', emptyInfo), fields: [newField({ name: 'temperature', number: 1 })] }] },
  ],
};

const checked = (draft: Draft, errors: Issue[] = []): Check => ({
  draft, errors, warnings: [], previews: { 'proto/oven/v1/oven.proto': `file of ${draft.modules[0]?.comment}` }, changes: [], suggestedVersion: '1.0.0',
});

const project = (draft: Draft, revision: string): Project => ({
  directory: '/p', version: '1.0.0', revision, published: null, loadWarnings: [],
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
    changes: [{ code: 'module.comment', impact: 'documentation', module: 'oven', path: 'oven.v1', before: 'Disk', after: 'Mine' }],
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
      messages: [newMessage('NewStructure'), { ...newMessage('Report', emptyInfo), fields: [newField({ name: 'part', type: 'oven.v1.NewStructure' })] }],
    }],
  };
  render(<Editor initial={project(used, 'r1')} onClose={() => {}} />);
  await userEvent.click(screen.getByText('Add structure'));
  expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('NewStructure2');

  await userEvent.click(screen.getByRole('button', { name: 'NewStructure' }));
  await userEvent.click(screen.getByText('Delete'));
  expect(screen.getByText('Delete oven.v1.NewStructure?')).toBeTruthy();
  expect(screen.getAllByText('oven.v1.Report.part').length).toBeGreaterThan(1);
  await userEvent.click(screen.getAllByText('Delete').at(-1)!);
  expect(screen.queryByRole('button', { name: 'NewStructure' })).toBeNull();
});

it('asks before it closes a project with unsaved changes', async () => {
  vi.spyOn(api, 'close').mockResolvedValue(undefined);
  const onClose = vi.fn();
  render(<Editor initial={project(start, 'r1')} onClose={onClose} />);
  await describeModule('New');
  await userEvent.tab();
  await userEvent.click(screen.getByText('← Projects'));
  expect(onClose).not.toHaveBeenCalled();
  await userEvent.click(screen.getByText('Close without saving'));
  await vi.waitFor(() => expect(onClose).toHaveBeenCalledOnce());
});

it('refuses a module name that is not valid or already used', async () => {
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await userEvent.click(screen.getByText('Add module'));
  const name = within(screen.getByRole('dialog')).getByLabelText('Module name');
  await userEvent.type(name, 'Oven');
  await userEvent.click(screen.getByText('Create'));
  expect(screen.getByRole('alert').textContent).toContain('not a valid module name');
  await userEvent.clear(name);
  await userEvent.type(name, 'oven');
  await userEvent.click(screen.getByText('Create'));
  expect(screen.getByRole('alert').textContent).toContain('already used');
  await userEvent.clear(name);
  await userEvent.type(name, 'radio');
  await userEvent.click(screen.getByText('Create'));
  expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('radio');
});

/** An answer of the server that arrives when the test decides. */
const delayed = <T,>() => {
  let resolve: (value: T) => void = () => {};
  const promise = new Promise<T>((done) => (resolve = done));
  return { promise, resolve: (value: T) => act(async () => resolve(value)) };
};

it('keeps the edits and the history of the user that were made while a save ran', async () => {
  const answer = delayed<Project>();
  const save = vi.spyOn(api, 'save').mockReturnValueOnce(answer.promise).mockImplementation(async (draft) => project(draft, 'r3'));
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('Sent');
  await userEvent.tab();
  await vi.waitFor(() => expect(saveButton().disabled).toBe(false));
  await userEvent.click(saveButton());
  await describeModule('Later');
  await userEvent.tab();
  await vi.waitFor(() => expect(vi.mocked(api.check).mock.lastCall![0].modules[0]!.comment).toBe('Later'));
  const checks = vi.mocked(api.check).mock.calls.length;
  await answer.resolve(project(save.mock.calls[0]![0], 'r2'));

  expect(screen.getByLabelText('Description')).toHaveProperty('value', 'Later');
  expect(screen.getByText('Unsaved changes')).toBeTruthy();
  expect((screen.getByRole('button', { name: 'Undo' }) as HTMLButtonElement).disabled).toBe(false);
  await vi.waitFor(() => expect(vi.mocked(api.check).mock.calls.length).toBeGreaterThan(checks));
  await vi.waitFor(() => expect(saveButton().disabled).toBe(false));
  await userEvent.click(saveButton());
  await screen.findByText('Saved');
  expect(save.mock.lastCall![0].modules[0]!.comment).toBe('Later');
  expect(save.mock.lastCall![1]).toBe('r2');
});

it('keeps the edits that were made while "Save mine" ran', async () => {
  const answer = delayed<Project>();
  const save = vi.spyOn(api, 'save').mockRejectedValueOnce(changedOnDisk()).mockReturnValueOnce(answer.promise);
  vi.spyOn(api, 'reload').mockResolvedValue(project(start, 'r2'));
  vi.spyOn(api, 'compare').mockResolvedValue({ name: 'Example', version: '1.0.0', changes: [] });
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('Sent');
  await userEvent.tab();
  await vi.waitFor(() => expect(saveButton().disabled).toBe(false));
  await userEvent.click(saveButton());
  await userEvent.click(await screen.findByText('Save mine'));
  await describeModule('Later');
  await userEvent.tab();
  await answer.resolve(project(save.mock.calls[1]![0], 'r3'));

  expect(screen.getByLabelText('Description')).toHaveProperty('value', 'Later');
  expect(screen.getByText('Unsaved changes')).toBeTruthy();
});

it('does not allow editing while it publishes', async () => {
  const answer = delayed<Project>();
  vi.spyOn(api, 'save').mockImplementation(async (draft) => project(draft, 'r2'));
  const publish = vi.spyOn(api, 'publish').mockReturnValue(answer.promise);
  const { container } = render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('New');
  await userEvent.tab();
  await vi.waitFor(() => expect(saveButton().disabled).toBe(false));
  await userEvent.click(saveButton());
  await screen.findByText('Saved');
  await userEvent.click(screen.getByRole('tab', { name: /Changes/ }));
  await userEvent.click(screen.getByRole('button', { name: 'Publish' }));

  const inert = () => [...container.querySelectorAll('[inert]')].map((element) => element.className);
  const undo = screen.getByRole('button', { name: 'Undo' }) as HTMLButtonElement;
  expect(publish).toHaveBeenCalledOnce();
  expect(inert()).toEqual(['tree', 'content']);
  expect(undo.disabled).toBe(true);
  await act(async () => void fireEvent.keyDown(window, { key: 'z', ctrlKey: true }));
  expect(screen.getByLabelText('Description')).toHaveProperty('value', 'New');

  await answer.resolve(project({ ...start, modules: [{ ...start.modules[0]!, comment: 'New' }] }, 'r3'));
  expect(inert()).toEqual([]);
  expect(undo.disabled).toBe(false);
  await act(async () => void fireEvent.keyDown(window, { key: 'z', ctrlKey: true }));
  expect(screen.getByLabelText('Description')).toHaveProperty('value', '');
});

it('creates the documents after publishing, and shows what is missing', async () => {
  const saved = project(start, 'r1');
  vi.spyOn(api, 'publish').mockResolvedValue({ ...project(start, 'r2'), published: start.modules });
  const create = vi.spyOn(api, 'createDocuments').mockResolvedValue({
    folder: '/p/documents', files: [], warnings: [{ code: 'documents.no_browser', location: '', parameters: [] }],
  });
  render(<Editor initial={saved} onClose={() => {}} />);
  await userEvent.click(screen.getByRole('tab', { name: /Changes/ }));
  expect(screen.queryByRole('button', { name: 'Create documents again' })).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'Publish' }));

  await screen.findByText('The documents of version 1.0.0 are in /p/documents.');
  screen.getByText(/No PDF files were created/);
  expect(create).toHaveBeenCalledOnce();
  await userEvent.click(screen.getByRole('button', { name: 'Create documents again' }));
  await vi.waitFor(() => expect(create).toHaveBeenCalledTimes(2));
});

it('saves and publishes in one step, and offers no documents while there are changes', async () => {
  const before = { ...project(start, 'r1'), published: start.modules };
  vi.spyOn(api, 'check').mockImplementation(async (draft) => ({
    ...checked(draft), changes: [{ code: 'module.comment', impact: 'documentation', module: 'oven', path: 'oven.v1', before: '', after: 'New' }], suggestedVersion: '1.0.1',
  }));
  const save = vi.spyOn(api, 'save').mockImplementation(async (draft) => ({ ...project(draft, 'r2'), published: start.modules }));
  const publish = vi.spyOn(api, 'publish').mockImplementation(async () => ({ ...project(save.mock.lastCall![0], 'r3'), version: '1.0.1', published: start.modules }));
  const create = vi.spyOn(api, 'createDocuments').mockResolvedValue({ folder: '/p/documents', files: [], warnings: [] });
  render(<Editor initial={before} onClose={() => {}} />);
  await userEvent.click(screen.getByRole('tab', { name: /Changes/ }));
  expect(screen.queryByLabelText('New version')).toBeNull();

  await describeModule('New');
  await userEvent.tab();
  const button = await screen.findByRole('button', { name: 'Save and publish' });
  expect(screen.queryByText('Create documents again')).toBeNull();
  await vi.waitFor(() => expect(screen.getByLabelText('New version')).toHaveProperty('value', '1.0.1'));
  await vi.waitFor(() => expect(button).toHaveProperty('disabled', false));
  await userEvent.click(button);

  await screen.findByText('The documents of version 1.0.1 are in /p/documents.');
  expect(publish).toHaveBeenCalledWith('1.0.1', 'r2');
  expect(create).toHaveBeenCalledOnce();
  expect(screen.getByText('Saved')).toBeTruthy();
  expect(screen.queryByText('Create documents again')).toBeNull();
});

it('does not publish when the files changed on disk', async () => {
  vi.spyOn(api, 'save').mockRejectedValue(changedOnDisk());
  vi.spyOn(api, 'reload').mockResolvedValue(project(start, 'r2'));
  vi.spyOn(api, 'compare').mockResolvedValue({ name: 'Example', version: '1.0.0', changes: [] });
  const publish = vi.spyOn(api, 'publish');
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await userEvent.click(screen.getByRole('tab', { name: /Changes/ }));
  await describeModule('Mine');
  await userEvent.tab();
  const button = await screen.findByRole('button', { name: 'Save and publish' });
  await vi.waitFor(() => expect(button).toHaveProperty('disabled', false));
  await userEvent.click(button);

  await screen.findByText('The files changed on disk');
  expect(publish).not.toHaveBeenCalled();
  expect(screen.queryByText(/is published\./)).toBeNull();
});

it('keeps the message that a version is published if the documents fail', async () => {
  vi.spyOn(api, 'publish').mockResolvedValue({ ...project(start, 'r2'), published: start.modules });
  vi.spyOn(api, 'createDocuments').mockRejectedValue(new ApiError([{ code: 'documents.no_messages', location: '', parameters: [] }]));
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await userEvent.click(screen.getByRole('tab', { name: /Changes/ }));
  await userEvent.click(screen.getByRole('button', { name: 'Publish' }));

  await screen.findByText(/contains only structures/);
  screen.getByText(/Version 1.0.0 is published/);
});

it('does not allow editing while it adds a file', async () => {
  const answer = delayed<Project>();
  vi.spyOn(api, 'include').mockReturnValue(answer.promise);
  const unlisted = { code: 'project.module_unlisted', location: 'proto/extra/v1/extra.proto', parameters: [] };
  const { container } = render(<Editor initial={{ ...project(start, 'r1'), loadWarnings: [unlisted] }} onClose={() => {}} />);
  await userEvent.click(screen.getByRole('button', { name: /extra\.proto/ }));
  expect(container.querySelectorAll('[inert]')).toHaveLength(2);

  await answer.resolve(project(start, 'r2'));
  expect(container.querySelectorAll('[inert]')).toHaveLength(0);
});

it('repeats a check that the server did not answer, until it succeeds or the draft changes', async () => {
  vi.useFakeTimers();
  try {
    const unreachable = new ApiError([{ code: 'server.unreachable', location: '', parameters: [] }]);
    const check = vi.spyOn(api, 'check').mockRejectedValue(unreachable);
    render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
    const type = (text: string) => fireEvent.change(screen.getByLabelText('Description'), { target: { value: text } });
    const commit = () => fireEvent.blur(screen.getByLabelText('Description'));
    const wait = (time: number) => act(async () => void (await vi.advanceTimersByTimeAsync(time)));

    type('First');
    commit();
    await wait(150);
    expect(check).toHaveBeenCalledTimes(1);
    await wait(1999);
    expect(check).toHaveBeenCalledTimes(1);
    await wait(1);
    expect(check).toHaveBeenCalledTimes(2);

    type('Second');
    commit();
    check.mockImplementation(async (draft) => checked(draft));
    await wait(150);
    expect(check).toHaveBeenCalledTimes(3);
    expect(check.mock.lastCall![0].modules[0]!.comment).toBe('Second');
    expect(saveButton().disabled).toBe(false);
    await wait(10_000);
    expect(check).toHaveBeenCalledTimes(3);

    check.mockRejectedValueOnce(unreachable);
    type('Third');
    commit();
    await wait(150);
    expect(saveButton().disabled).toBe(true);
    await wait(2000);
    expect(saveButton().disabled).toBe(false);
    expect(screen.queryByRole('alert')).toBeNull();
  } finally {
    vi.useRealTimers();
  }
});

it('stops repeating a check when the editor is closed while it runs', async () => {
  vi.useFakeTimers();
  try {
    let fail: (error: Error) => void = () => {};
    const check = vi.spyOn(api, 'check').mockReturnValue(new Promise((_, reject) => (fail = reject)));
    const { unmount } = render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
    fireEvent.change(screen.getByLabelText('Description'), { target: { value: 'New' } });
    fireEvent.blur(screen.getByLabelText('Description'));
    await act(async () => void (await vi.advanceTimersByTimeAsync(150)));
    unmount();
    await act(async () => fail(new ApiError([{ code: 'server.unreachable', location: '', parameters: [] }])));
    await vi.advanceTimersByTimeAsync(10_000);

    expect(check).toHaveBeenCalledOnce();
  } finally {
    vi.useRealTimers();
  }
});

const twoModules: Draft = {
  ...start,
  modules: [start.modules[0]!, { ...newModule('common'), messages: [newMessage('Header')] }],
};
const treeNode = (name: string) => within(screen.getByRole('navigation')).getByRole('button', { name: new RegExp(`${name}$`) });

it('moves a type by dropping it on another module, and undoes it', async () => {
  const published = { ...project(twoModules, 'r1'), published: twoModules.modules };
  render(<Editor initial={published} onClose={() => {}} />);
  const dataTransfer = { setData: () => {}, effectAllowed: '' };

  await userEvent.click(screen.getByLabelText('Expand common'));
  fireEvent.dragStart(treeNode('Report'), { dataTransfer });
  fireEvent.dragOver(treeNode('Header'), { dataTransfer });
  fireEvent.drop(treeNode('Header'), { dataTransfer });

  expect(screen.getByText(/Report is now in common.*breaking change/)).toBeTruthy();
  expect((screen.getByLabelText('Module') as HTMLSelectElement).selectedOptions[0]!.text).toBe('common');

  await userEvent.click(screen.getByText('Undo'));
  expect(screen.queryByText(/Report is now in common/)).toBeNull();
});

it('moves a type with the list of modules, unless the name is used there', async () => {
  const used = { ...twoModules, modules: [start.modules[0]!, { ...newModule('common'), messages: [newMessage('Header'), newMessage('Report')] }] };
  render(<Editor initial={project(used, 'r1')} onClose={() => {}} />);

  await userEvent.click(screen.getByLabelText('Expand common'));
  await userEvent.click(treeNode('Header'));
  await userEvent.selectOptions(screen.getByLabelText('Module'), 'oven');
  expect(screen.getByText(/Header is now in oven/)).toBeTruthy();

  await userEvent.click(screen.getAllByRole('button', { name: /Report$/ })[0]!);
  await userEvent.selectOptions(screen.getByLabelText('Module'), 'common');
  expect(screen.getByText(/common already contains the name Report/)).toBeTruthy();
});

it('loads proto files as new modules and selects the first one', async () => {
  const loaded = { ...start, modules: [...start.modules, newModule('mixer')] };
  const load = vi.spyOn(api, 'importFiles').mockResolvedValue(project(loaded, 'r2'));
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  const file = new File(['package mixer.v1;'], 'mixer.proto');
  file.text ??= async () => 'package mixer.v1;';

  await userEvent.upload(screen.getByLabelText('Load .proto files', { selector: 'input' }), file);

  await vi.waitFor(() => expect(load).toHaveBeenCalledWith([{ name: 'mixer.proto', content: 'package mixer.v1;' }], 'r1'));
  await vi.waitFor(() => expect((screen.getByLabelText('Module name') as HTMLInputElement).value).toBe('mixer'));
});

it('does not load proto files over unsaved changes', async () => {
  render(<Editor initial={project(start, 'r1')} onClose={() => {}} />);
  await describeModule('New');
  await userEvent.tab();

  expect((screen.getByRole('button', { name: 'Load .proto files' }) as HTMLButtonElement).disabled).toBe(true);
});
