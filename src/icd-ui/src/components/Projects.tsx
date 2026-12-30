import { useCallback, useEffect, useState } from 'react';
import { ApiError, api, toIssues } from '../api/client';
import type { AppState, Issue, Project, ProjectSummary } from '../api/types';
import { t } from '../texts';
import { type Blocked, BlockedDialog } from './BlockedDialog';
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
  const [dialog, setDialog] = useState<'folder' | 'new' | null>(null);
  const [blocked, setBlocked] = useState<Blocked | null>(null);
  const [opening, setOpening] = useState(false);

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

  const open = async (project: ProjectSummary, confirmed: boolean) => {
    setOpening(true);
    setProblems([]);
    try {
      onOpen(await api.open(project.directory, confirmed));
    } catch (error) {
      if (error instanceof ApiError && error.git) {
        setBlocked({ project, issues: error.issues, git: error.git });
      } else {
        setBlocked(null);
        setProblems(toIssues(error));
      }
    } finally {
      setOpening(false);
    }
  };

  /** The files of a new project are not committed yet. The user knows that, so do not ask. */
  const openNew = async (directory: string) => {
    try {
      onOpen(await api.open(directory, true));
    } catch (error) {
      await load();
      setProblems(toIssues(error));
    }
  };

  const missing: Issue[] = [];
  if (state && !state.bufVersion) {
    missing.push({ code: 'tool.buf_missing', location: '', parameters: [] });
  }
  if (state && !state.gitFound) {
    missing.push({ code: 'git.missing', location: '', parameters: [] });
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
          <button type="button" className="primary" onClick={() => setDialog('folder')}>
            {t('projects.choose')}
          </button>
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
            <button type="button" className="primary" onClick={() => setDialog('new')}>
              {t('projects.new')}
            </button>
          </div>
          {projects?.length === 0 && <p className="empty">{t('projects.none')}</p>}
          {projects && projects.length > 0 && (
            <ProjectTable projects={projects} opening={opening} onOpen={(project) => void open(project, false)} />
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
      {dialog === 'new' && state?.root && (
        <NewProjectDialog
          parent={state.root}
          onClose={() => setDialog(null)}
          onCreated={(directory) => {
            setDialog(null);
            void openNew(directory);
          }}
        />
      )}
      {blocked && (
        <BlockedDialog
          blocked={blocked} opening={opening} onClose={() => setBlocked(null)}
          onOpen={() => void open(blocked.project, true)}
        />
      )}
    </main>
  );
}
