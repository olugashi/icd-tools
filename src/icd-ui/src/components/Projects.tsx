import { useCallback, useEffect, useRef, useState } from 'react';
import { api, toIssues } from '../api/client';
import type { AppState, Issue, Project, ProjectSummary } from '../api/types';
import { t } from '../texts';
import { Problems } from './common';
import { FolderDialog } from './FolderDialog';
import { NewProjectDialog } from './NewProjectDialog';
import { ProjectTable } from './ProjectTable';
import { ThemeSelect } from './ThemeSelect';

/** The start screen: the projects of one folder. */
export function Projects({ onOpen }: { onOpen: (project: Project) => void }) {
  const [state, setState] = useState<AppState | null>(null);
  const [projects, setProjects] = useState<ProjectSummary[] | null>(null);
  const [problems, setProblems] = useState<Issue[]>([]);
  const [dialog, setDialog] = useState<'folder' | 'open' | 'new' | null>(null);
  const [opening, setOpening] = useState(false);

  const [showRemoved, setShowRemoved] = useState(false);
  const [notice, setNotice] = useState('');
  const noticeText = useRef<HTMLParagraphElement>(null);
  // The button that was pressed is gone, so the focus needs another place.
  useEffect(() => noticeText.current?.focus(), [notice]);

  const load = useCallback(async () => {
    try {
      setState(await api.state());
      setProjects(await api.projects());
      setProblems([]);
    } catch (error) {
      setProblems(toIssues(error));
    }
  }, []);
  useEffect(() => void load(), [load]);

  const open = async (directory: string) => {
    setOpening(true);
    setProblems([]);
    try {
      onOpen(await api.open(directory));
    } catch (error) {
      setProblems(toIssues(error));
    } finally {
      setOpening(false);
    }
  };

  const setRemoved = async (project: ProjectSummary, removed: boolean) => {
    try {
      await api.setRemoved(project.directory, removed);
      await load();
      setNotice(t(removed ? 'projects.removed' : 'projects.restored', project.name ?? project.folder));
    } catch (error) {
      setProblems(toIssues(error));
    }
  };
  const removedCount = projects?.filter((project) => project.removed).length ?? 0;
  const shown = projects?.filter((project) => showRemoved || !project.removed) ?? [];

  const missing: Issue[] = [];
  if (state && !state.bufVersion) {
    missing.push({ code: 'tool.buf_missing', location: '', parameters: [] });
  }

  return (
    <main className="projects">
      <header className="page-header">
        <div>
          <p className="product">{t('app.name')}</p>
          <h1>{t('projects.title')}</h1>
        </div>
        <ThemeSelect />
      </header>
      <Problems issues={[...missing, ...problems]} />
      {state && !state.root && (
        <section className="empty">
          <p>{t('projects.no_root')}</p>
          <div className="buttons">
            <button type="button" className="primary" onClick={() => setDialog('open')}>
              {t('projects.open_folder')}
            </button>
            <button type="button" onClick={() => setDialog('new')}>
              {t('projects.new')}
            </button>
            <button type="button" onClick={() => setDialog('folder')}>
              {t('projects.choose')}
            </button>
          </div>
        </section>
      )}
      {state?.root && (
        <>
          <div className="toolbar">
            <div>
              <span className="label">{t('projects.root')}</span>
              <code>{state.root}</code>
            </div>
            <button type="button" onClick={() => setDialog('folder')}>
              {t('projects.change')}
            </button>
            <button type="button" onClick={() => void load()}>
              {t('projects.refresh')}
            </button>
            <button type="button" onClick={() => setDialog('open')}>
              {t('projects.open_folder')}
            </button>
            <button type="button" className="primary" onClick={() => setDialog('new')}>
              {t('projects.new')}
            </button>
          </div>
          {projects?.length === 0 && <p className="empty">{t('projects.none')}</p>}
          {notice && (
            <p className="message info" role="status" tabIndex={-1} ref={noticeText}>
              {notice}
            </p>
          )}
          {removedCount > 0 && shown.length === 0 && <p className="empty">{t('projects.all_removed')}</p>}
          {shown.length > 0 && (
            <ProjectTable
              projects={shown} opening={opening} onOpen={(project) => void open(project.directory)}
              onRemove={(project, removed) => void setRemoved(project, removed)}
            />
          )}
          {removedCount > 0 && (
            <button type="button" className="link" onClick={() => setShowRemoved(!showRemoved)}>
              {showRemoved ? t('projects.hide_removed') : t('projects.show_removed', removedCount)}
            </button>
          )}
        </>
      )}
      {dialog === 'folder' && (
        <FolderDialog
          start={state?.root ?? undefined}
          onClose={() => setDialog(null)}
          onSelect={async (path) => {
            await api.setRoot(path);
            setDialog(null);
            await load();
          }}
        />
      )}
      {dialog === 'open' && (
        <FolderDialog
          start={state?.root ?? undefined} onClose={() => setDialog(null)}
          onSelect={async (path) => onOpen(await api.open(path))}
        />
      )}
      {dialog === 'new' && (
        <NewProjectDialog
          start={state?.root ?? undefined}
          onClose={() => setDialog(null)}
          onCreated={(directory) => {
            setDialog(null);
            void open(directory);
          }}
        />
      )}
    </main>
  );
}
