import { useCallback, useMemo, useState } from 'react';
import { api } from '../api/client';
import type { Draft, Enum, Message, Module, Project } from '../api/types';
import { allTypes, elementPathOf, getAt, modulePathOf, newItem, newModule, parentPathOf, type NewItem, type Path, removeAt, updateAt } from '../model/draft';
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

  const remove = (path: Path) => {
    edit((current) => removeAt(current, path));
    setSelection(parentPathOf(path) || (draft.modules.length > 1 ? 'modules/0' : ''));
    setDeleting(null);
  };

  /** What the editors of a module, a message and an enum have in common. */
  const common = {
    path: selection, draft, edit, issues: issuesIn([...check.errors, ...check.warnings], selection),
    onDelete: () => setDeleting(selection), onSelect: setSelection,
  };

  return (
    <div className="editor">
      <header className="top-bar">
        <div className="identity">
          <strong>{draft.name}</strong>
          {project.git.branch && <span className="branch">{project.git.branch}</span>}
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
          onSelect={setSelection}
          onAdd={add}
          onAddModule={() => setDialog('module')}
          onInclude={(path) => void include(path)}
        />
        <main className="content" inert={locked}>
          {!selected && <p className="empty">{t('editor.select')}</p>}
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
