import { useCallback, useMemo, useState } from 'react';
import { api } from '../api/client';
import type { Draft, Enum, Message, Module, Project } from '../api/types';
import { allTypes, elementPathOf, fullName, getAt, modulePathOf, moveToModule, newItem, newModule, parentPathOf, type NewItem, type Path, removeAt, updateAt } from '../model/draft';
import { createTypeNames } from '../model/fieldTypes';
import { issuesIn, isUnlisted } from '../model/issues';
import { t } from '../texts';
import { Problems } from './common';
import { CloseDialog, ConflictDialog, DeleteDialog, NewModuleDialog } from './EditorDialogs';
import { EnumEditor } from './EnumEditor';
import { ExportDialog } from './ExportDialog';
import { MessageEditor } from './MessageEditor';
import { ModuleEditor } from './ModuleEditor';
import { ModuleTree } from './ModuleTree';
import { SidePanel, type Tab } from './SidePanel';
import { ThemeSelect } from './ThemeSelect';
import { useDraft } from './useDraft';
import { useSaving } from './useSaving';
import { useLeaveWarning, useShortcuts } from './useShortcuts';

const firstModule = (draft: Draft): Path => (draft.modules.length > 0 ? 'modules/0' : '');

/** The screen of an open project. It connects the tree, the selected element and the side panel. */
export function Editor({ initial, onClose }: { initial: Project; onClose: () => void }) {
  const model = useDraft(initial);
  const { project, draft, check, dirty, edit } = model;
  const [selection, setSelection] = useState<Path>(firstModule(draft));
  const [tab, setTab] = useState<Tab>('preview');
  const [dialog, setDialog] = useState<'close' | 'module' | 'export' | null>(null);
  /** The result of the last move. With a type, it is true only while that type exists. */
  const [notice, setNotice] = useState<{ text: string; type?: string } | null>(null);
  const select = (path: Path) => {
    setSelection(path);
    setNotice(null);
  };
  const [deleting, setDeleting] = useState<Path | null>(null);

  // Publishing and adding a file replace the draft, so it must not change until the answer is there.
  const [locked, setLocked] = useState(false);
  const replaceWith = async (request: () => Promise<Project>) => {
    setLocked(true);
    try {
      model.replace(await request());
    } finally {
      setLocked(false);
    }
  };

  const saving = useSaving(model, useCallback(() => setTab('problems'), []));
  const { busy, canSave, conflict } = saving;
  useShortcuts({
    onSave: saving.saveWhenChecked,
    onUndo: locked ? () => {} : model.undo,
    onRedo: locked ? () => {} : model.redo,
  });
  useLeaveWarning(dirty);

  const selected = selection ? getAt<Module | Message | Enum>(draft, selection) : undefined;
  const module = selection ? getAt<Module>(draft, modulePathOf(selection)) : undefined;
  const moduleName = module?.name ?? '';
  // Most edits do not change the list of types. Keep it, so that the rows of the table are not drawn again.
  const typeKey = JSON.stringify(allTypes(draft).map((type) => [type.module.name, type.module.package, type.name, type.kind]));
  const types = useMemo(() => createTypeNames(draft, moduleName), [typeKey, moduleName]);

  const close = async () => {
    await api.close().catch(() => undefined);
    onClose();
  };

  const add = (parent: Path, kind: NewItem) => {
    const { list, index, item } = newItem(draft, parent, kind);
    edit((current) => updateAt<unknown[]>(current, list, (items) => [...items, item]));
    setSelection(`${list}/${index}`);
  };

  const move = (path: Path, target: number) => {
    const { name } = getAt<Message | Enum>(draft, path)!;
    const to = draft.modules[target]!.name;
    const moved = moveToModule(draft, path, target);
    if (!moved) {
      setNotice({ text: t('move.name_used', name, to) });
      return;
    }
    edit((current) => moveToModule(current, path, target)?.draft ?? current);
    const before = fullName(draft, path);
    const published = allTypes({ name: '', modules: project.published ?? [] }).some((type) => type.name === before);
    setSelection(moved.path);
    setNotice({ text: t(published ? 'move.breaking' : 'move.done', name, to), type: fullName(moved.draft, moved.path) });
  };

  const addModule = (name: string) => {
    edit((current) => ({ ...current, modules: [...current.modules, newModule(name)] }));
    setSelection(`modules/${draft.modules.length}`);
    setDialog(null);
  };

  const include = (path: string) =>
    saving.run(async () => {
      const name = path.split('/').at(-1)!.replace(/\.proto$/, '').replace(/^\d+/, '');
      await replaceWith(() => api.include(path, name, project.revision));
      setSelection(`modules/${draft.modules.length}`);
    });

  const importFiles = (files: File[]) =>
    saving.run(async () => {
      const content = await Promise.all(files.map(async (file) => ({ name: file.name, content: await file.text() })));
      await replaceWith(() => api.importFiles(content, project.revision));
      select(`modules/${draft.modules.length}`);
    });

  const remove = (path: Path) => {
    edit((current) => removeAt(current, path));
    setSelection(parentPathOf(path) || (draft.modules.length > 1 ? 'modules/0' : ''));
    setDeleting(null);
  };

  /** What the editors of a module, a message and an enum have in common. */
  const common = {
    path: selection, draft, edit, issues: issuesIn([...check.errors, ...check.warnings], selection),
    onDelete: () => setDeleting(selection), onSelect: select,
  };

  return (
    <div className="editor">
      <header className="top-bar">
        <div className="identity">
          <strong>{draft.name}</strong>
          <span className="hint">
            {project.published ? t('editor.published', project.version) : t('editor.not_published')}
          </span>
        </div>
        <span className={dirty ? 'save-state dirty' : 'save-state'} role="status">
          {dirty ? t('editor.unsaved') : t('editor.saved')}
        </span>
        <button type="button" disabled={!model.canUndo || locked} onClick={model.undo}>
          {t('editor.undo')}
        </button>
        <button type="button" disabled={!model.canRedo || locked} onClick={model.redo}>
          {t('editor.redo')}
        </button>
        <button type="button" className="primary" disabled={!canSave} onClick={() => void saving.save()}>
          {t('editor.save')}
        </button>
        <button type="button" onClick={() => setDialog('export')}>
          {t('export.open')}
        </button>
        <button type="button" onClick={() => (dirty ? setDialog('close') : void close())}>
          {t('editor.close')}
        </button>
        <ThemeSelect />
      </header>
      <Problems issues={model.problems} />
      <div className="columns">
        <ModuleTree
          inert={locked}
          draft={draft}
          selection={selection}
          problems={new Set(check.errors.map((issue) => elementPathOf(issue.location)))}
          unlisted={project.loadWarnings.filter(isUnlisted).map((issue) => issue.location)}
          canInclude={!dirty && !busy}
          onSelect={select}
          onAdd={add}
          onMove={move}
          onAddModule={() => setDialog('module')}
          onInclude={(path) => void include(path)}
          onImport={(files) => void importFiles(files)}
        />
        <main className="content" inert={locked}>
          {!selected && <p className="empty">{t('editor.select')}</p>}
          {notice && (!notice.type || allTypes(draft).some((type) => type.name === notice.type)) && (
            <p className="message info" role="status">
              {notice.text}
            </p>
          )}
          {/* The same as dragging in the tree, for the keyboard. */}
          {selected && parentPathOf(selection) === modulePathOf(selection) && (
            <label className="module-select">
              {t('move.module')}
              <select
                value={modulePathOf(selection).split('/')[1]}
                onChange={(event) => move(selection, Number(event.target.value))}
              >
                {draft.modules.map((item, index) => (
                  <option key={index} value={index}>
                    {item.name}
                  </option>
                ))}
              </select>
            </label>
          )}
          {selected && 'package' in selected && <ModuleEditor key={selection} module={selected} {...common} />}
          {selected && 'fields' in selected && <MessageEditor key={selection} message={selected} types={types} {...common} />}
          {selected && 'values' in selected && (
            <EnumEditor key={selection} item={selected} published={project.published} {...common} />
          )}
        </main>
        <SidePanel
          model={model} tab={tab} busy={busy} file={module?.path} onTab={setTab}
          onSelect={(issue) => setSelection(elementPathOf(issue.location))}
          onPublish={(version) => replaceWith(() => api.publish(version, project.revision))}
        />
      </div>
      {dialog === 'close' && <CloseDialog onClose={() => setDialog(null)} onDiscard={() => void close()} />}
      {dialog === 'export' && <ExportDialog pending={check.changes.length > 0} onClose={() => setDialog(null)} />}
      {dialog === 'module' && (
        <NewModuleDialog used={draft.modules.map((item) => item.name)} onClose={() => setDialog(null)} onCreate={addModule} />
      )}
      {deleting && <DeleteDialog draft={draft} path={deleting} onClose={() => setDeleting(null)} onDelete={() => remove(deleting)} />}
      {conflict && (
        <ConflictDialog
          conflict={conflict} busy={busy} onClose={saving.dismissConflict}
          onLoad={() => {
            model.replace(conflict.disk);
            setSelection(firstModule(conflict.disk.check.draft));
            saving.dismissConflict();
          }}
          onOverwrite={() => void saving.overwrite(conflict)}
        />
      )}
    </div>
  );
}
