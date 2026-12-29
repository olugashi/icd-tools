import { useCallback, useEffect, useMemo, useState } from 'react';
import { ApiError, api } from '../api/client';
import type { Change, Draft, Enum, Issue, Message, Module, Project } from '../api/types';
import {
  allTypes, emptyInfo, findUsages, fullName, getAt, newEnum, newMessage, newModule, type Path, removeAt, updateAt,
} from '../model/draft';
import { createTypeNames } from '../model/fieldTypes';
import { ThemeSelect } from './ThemeSelect';
import { t } from '../texts';
import { ChangeList, ChangesPanel } from './ChangesPanel';
import { Dialog, Problems, toIssues } from './common';
import { EnumEditor } from './EnumEditor';
import { MessageEditor } from './MessageEditor';
import { ModuleEditor } from './ModuleEditor';
import { ExportDialog } from './ExportDialog';
import { ModuleTree, type NewItem } from './ModuleTree';
import { ProblemsPanel } from './ProblemsPanel';
import { useDraft } from './useDraft';

export type Edit = (change: (draft: Draft) => Draft) => void;
type Tab = 'preview' | 'problems' | 'changes';

/** The path of the module, message or enum that contains a location. */
function ownerOf(location: string): Path {
  const match = /^modules\/\d+(\/messages\/\d+)*(\/enums\/\d+)?/.exec(location);
  return match?.[0] ?? '';
}

/** Finds a name that no neighbour uses. */
function freeName(base: string, used: string[]): string {
  let name = base;
  for (let index = 2; used.includes(name); index++) {
    name = `${base}${index}`;
  }
  return name;
}

export function Editor({ initial, onClose }: { initial: Project; onClose: () => void }) {
  const model = useDraft(initial);
  const { project, draft, check, dirty, edit } = model;
  const [selection, setSelection] = useState<Path>(draft.modules.length > 0 ? 'modules/0' : '');
  const [tab, setTab] = useState<Tab>('preview');
  const [busy, setBusy] = useState(false);
  const [dialog, setDialog] = useState<'close' | 'module' | 'export' | null>(null);
  const [deleting, setDeleting] = useState<Path | null>(null);
  const [conflict, setConflict] = useState<{ disk: Project; changes: Change[] } | null>(null);

  // Most edits do not change the list of types. Keep it, so that the rows of the table are not drawn again.
  const typeKey = JSON.stringify(allTypes(draft).map((type) => [type.module.name, type.module.package, type.name, type.kind]));
  const selected = selection ? getAt<Module | Message | Enum>(draft, selection) : undefined;
  const modulePath = selection.split('/').slice(0, 2).join('/');
  const module = selection ? getAt<Module>(draft, modulePath) : undefined;
  const moduleName = module?.name ?? '';
  const types = useMemo(() => createTypeNames(draft, moduleName), [typeKey, moduleName]);
  const hasErrors = check.errors.length > 0;

  const run = useCallback(
    async (action: () => Promise<void>) => {
      setBusy(true);
      try {
        await action();
      } catch (error) {
        model.setProblems(toIssues(error));
      } finally {
        setBusy(false);
      }
    },
    [model.setProblems],
  );

  const save = useCallback(
    () =>
      run(async () => {
        try {
          model.replace(await api.save(draft, project.revision));
        } catch (error) {
          if (!(error instanceof ApiError && error.has('project.changed_on_disk'))) {
            throw error;
          }
          const disk = await api.reload();
          const { changes } = await api.compare(draft, project.directory);
          setConflict({ disk, changes });
        }
      }),
    [run, model.replace, draft, project],
  );

  const canSave = dirty && !hasErrors && !model.pending && !busy;

  // Ctrl+S first accepts the text of the current cell. Save when the server has checked it.
  const [saveRequested, setSaveRequested] = useState(false);
  useEffect(() => {
    if (saveRequested && !busy && (!model.pending || model.problems.length > 0)) {
      setSaveRequested(false);
      if (canSave) {
        void save();
      } else if (hasErrors) {
        setTab('problems');
      }
    }
  }, [saveRequested, busy, model.pending, model.problems, canSave, hasErrors, save]);

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (!(event.ctrlKey || event.metaKey) || document.querySelector('dialog[open]')) {
        return;
      }
      const key = event.key.toLowerCase();
      const action = key === 's' ? 'save' : key === 'y' || (key === 'z' && event.shiftKey) ? 'redo' : key === 'z' ? 'undo' : null;
      if (!action) {
        return;
      }
      // While a cell contains text that is not accepted yet, undo belongs to the cell.
      const active = document.activeElement as HTMLElement | null;
      if (action !== 'save' && active?.dataset.uncommitted !== undefined) {
        return;
      }
      event.preventDefault();
      if (action === 'save') {
        active?.blur();
        active?.focus();
        setSaveRequested(true);
      } else if (action === 'undo') {
        model.undo();
      } else {
        model.redo();
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [model.undo, model.redo]);

  useEffect(() => {
    if (!dirty) {
      return;
    }
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);

  const close = async () => {
    await api.close().catch(() => undefined);
    onClose();
  };

  const add = (parent: Path, kind: NewItem) => {
    const list = kind === 'enums' ? 'enums' : 'messages';
    const container = getAt<Module | Message>(draft, parent)!;
    const used = [...container.messages, ...container.enums].map((item) => item.name);
    const item =
      kind === 'enums' ? newEnum(freeName('NewEnum', used))
      : kind === 'messages' ? newMessage(freeName('NewMessage', used), emptyInfo)
      : newMessage(freeName('NewStructure', used));
    edit((current) => updateAt<unknown[]>(current, `${parent}/${list}`, (items) => [...items, item]));
    setSelection(`${parent}/${list}/${container[list].length}`);
  };

  const remove = (path: Path) => {
    edit((current) => removeAt(current, path));
    const parent = path.split('/').slice(0, -2).join('/');
    setSelection(parent || (draft.modules.length > 1 ? 'modules/0' : ''));
    setDeleting(null);
  };

  const issuesAt = (path: Path) =>
    [...check.errors, ...check.warnings].filter((issue) => ownerOf(issue.location) === path);

  const publishBlock = dirty ? t('publish.save_first') : hasErrors ? t('publish.fix_first') : null;
  const count = check.errors.length + check.warnings.length;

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
        <button type="button" disabled={!model.canUndo} onClick={model.undo}>
          {t('editor.undo')}
        </button>
        <button type="button" disabled={!model.canRedo} onClick={model.redo}>
          {t('editor.redo')}
        </button>
        <button type="button" className="primary" disabled={!canSave} onClick={() => void save()}>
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
          draft={draft}
          selection={selection}
          problems={new Set(check.errors.map((issue) => ownerOf(issue.location)))}
          unlisted={project.loadWarnings.filter((issue) => issue.code === 'project.module_unlisted').map((i) => i.location)}
          canInclude={!dirty && !busy}
          onSelect={setSelection}
          onAdd={add}
          onAddModule={() => setDialog('module')}
          onInclude={(path) =>
            void run(async () => {
              const name = path.split('/').at(-1)!.replace(/\.proto$/, '').replace(/^\d+/, '');
              model.replace(await api.include(path, name, project.revision));
              setSelection(`modules/${draft.modules.length}`);
            })
          }
        />
        <main className="content">
          {!selected && <p className="empty">{t('editor.select')}</p>}
          {selected && 'package' in selected && (
            <ModuleEditor
              key={selection} module={selected} path={selection} draft={draft} edit={edit} issues={issuesAt(selection)}
              onDelete={() => setDeleting(selection)} onSelect={setSelection}
            />
          )}
          {selected && 'fields' in selected && (
            <MessageEditor
              key={selection} message={selected} path={selection} draft={draft} edit={edit} types={types}
              issues={issuesAt(selection)} onDelete={() => setDeleting(selection)} onSelect={setSelection}
            />
          )}
          {selected && 'values' in selected && (
            <EnumEditor
              key={selection} item={selected} path={selection} draft={draft} published={project.published} edit={edit}
              issues={issuesAt(selection)} onDelete={() => setDeleting(selection)} onSelect={setSelection}
            />
          )}
        </main>
        <aside className="side">
          <div className="tabs" role="tablist">
            {(['preview', 'problems', 'changes'] as const).map((name) => (
              <button
                key={name} type="button" role="tab" id={`tab-${name}`} aria-selected={tab === name}
                aria-controls="side-panel" onClick={() => setTab(name)}
              >
                {t(`panel.${name}`)}
                {name === 'problems' && count > 0 && (
                  <span className={hasErrors ? 'badge error' : 'badge'}>{count}</span>
                )}
                {name === 'changes' && check.changes.length > 0 && <span className="badge">{check.changes.length}</span>}
              </button>
            ))}
          </div>
          <div id="side-panel" role="tabpanel" aria-labelledby={`tab-${tab}`}>
            {tab === 'preview' &&
              (module ? (
                <pre className="preview" tabIndex={0}>
                  {check.previews[module.path]}
                </pre>
              ) : (
                <p className="hint">{t('preview.none')}</p>
              ))}
            {tab === 'problems' && (
              <ProblemsPanel
                draft={draft} errors={check.errors} warnings={check.warnings}
                loadWarnings={project.loadWarnings.filter((issue) => issue.code !== 'project.module_unlisted')}
                onSelect={(issue) => setSelection(ownerOf(issue.location))}
              />
            )}
            {tab === 'changes' && (
              <ChangesPanel
                draft={draft} check={check} version={project.published ? project.version : null}
                blocked={publishBlock} busy={busy}
                onPublish={async (version) => {
                  model.replace(await api.publish(version, project.revision));
                }}
              />
            )}
          </div>
        </aside>
      </div>
      {dialog === 'close' && (
        <Dialog
          title={t('editor.close')}
          onClose={() => setDialog(null)}
          actions={
            <button type="button" className="danger" onClick={() => void close()}>
              {t('editor.discard')}
            </button>
          }
        >
          <p>{t('editor.close_unsaved')}</p>
        </Dialog>
      )}
      {dialog === 'export' && <ExportDialog pending={check.changes.length > 0} onClose={() => setDialog(null)} />}
      {dialog === 'module' && (
        <NewModuleDialog
          used={draft.modules.map((item) => item.name)}
          onClose={() => setDialog(null)}
          onCreate={(name) => {
            edit((current) => ({ ...current, modules: [...current.modules, newModule(name)] }));
            setSelection(`modules/${draft.modules.length}`);
            setDialog(null);
          }}
        />
      )}
      {deleting && <DeleteDialog draft={draft} path={deleting} onClose={() => setDeleting(null)} onDelete={() => remove(deleting)} />}
      {conflict && (
        <Dialog
          title={t('conflict.title')}
          onClose={() => setConflict(null)}
          actions={
            <>
              <button
                type="button"
                onClick={() => {
                  model.replace(conflict.disk);
                  setSelection(conflict.disk.check.draft.modules.length > 0 ? 'modules/0' : '');
                  setConflict(null);
                }}
              >
                {t('conflict.load')}
              </button>
              <button
                type="button"
                className="danger"
                disabled={busy}
                onClick={() =>
                  void run(async () => {
                    const { revision } = conflict.disk;
                    setConflict(null);
                    model.replace(await api.save(draft, revision));
                  })
                }
              >
                {t('conflict.save')}
              </button>
            </>
          }
        >
          <p>{t('conflict.text')}</p>
          <ChangeList changes={conflict.changes} />
        </Dialog>
      )}
    </div>
  );
}

function NewModuleDialog({ used, onClose, onCreate }: { used: string[]; onClose: () => void; onCreate: (name: string) => void }) {
  const [name, setName] = useState('');
  const [issues, setIssues] = useState<Issue[]>([]);
  return (
    <Dialog
      title={t('module.new')}
      onClose={onClose}
      actions={
        <button type="submit" form="new-module" className="primary">
          {t('action.create')}
        </button>
      }
    >
      <form
        id="new-module"
        onSubmit={(event) => {
          event.preventDefault();
          const code = !/^[a-z][a-z0-9_]*$/.test(name) ? 'module.name_invalid' : used.includes(name) ? 'name.duplicate' : null;
          if (code) {
            setIssues([{ code, location: '', parameters: [name] }]);
          } else {
            onCreate(name);
          }
        }}
      >
        <label>
          {t('module.name')}
          <input autoFocus value={name} onChange={(event) => setName(event.target.value.trim())} />
        </label>
        <p className="hint">{t('module.name_hint')}</p>
        <Problems issues={issues} />
      </form>
    </Dialog>
  );
}

function DeleteDialog({ draft, path, onClose, onDelete }: { draft: Draft; path: Path; onClose: () => void; onDelete: () => void }) {
  const name = fullName(draft, path);
  const usages = findUsages(draft, name);
  return (
    <Dialog
      title={t('delete.title', name)}
      onClose={onClose}
      actions={
        <button type="button" className="danger" onClick={onDelete}>
          {t('action.delete')}
        </button>
      }
    >
      {path.split('/').length === 2 && <p>{t('delete.module')}</p>}
      {usages.length > 0 && (
        <>
          <p>{t('delete.used')}</p>
          <ul className="files">
            {usages.map((usage) => (
              <li key={usage.label}>
                <code>{usage.label}</code>
              </li>
            ))}
          </ul>
        </>
      )}
    </Dialog>
  );
}

/** Lists the fields that use a type, with links to their messages. */
export function Usages({ draft, path, onSelect }: { draft: Draft; path: Path; onSelect: (path: Path) => void }) {
  const usages = findUsages(draft, fullName(draft, path));
  return (
    <section className="usages">
      <h3>{t('type.usages')}</h3>
      {usages.length === 0 ? (
        <p className="hint">{t('type.no_usages')}</p>
      ) : (
        <ul>
          {usages.map((usage) => (
            <li key={usage.label}>
              <button type="button" className="link" onClick={() => onSelect(usage.path)}>
                {usage.label}
              </button>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

/** The issues of one property. */
export const issuesOf = (issues: Issue[], path: Path, property: string) =>
  issues.filter((issue) => issue.location === `${path}/${property}`);

