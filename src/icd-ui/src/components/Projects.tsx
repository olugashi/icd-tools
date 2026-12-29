import { useCallback, useEffect, useState } from 'react';
import { ApiError, api } from '../api/client';
import type { AppState, GitStatus, Issue, Project, ProjectSummary } from '../api/types';
import { issueText, t } from '../texts';
import { Dialog, Problems, toIssues } from './common';
import { ThemeSelect } from './ThemeSelect';
import { FolderDialog } from './FolderDialog';

export function gitText(git: GitStatus): string {
  if (git.result === 'notARepository') {
    return t('git.not_repository');
  }
  if (git.result !== 'ok') {
    return t('git.unknown');
  }
  if (git.conflicts?.length) {
    return t('git.conflicts');
  }
  const parts = [
    git.changed?.length ? t('git.changed', git.changed.length) : '',
    git.behind > 0 ? t('git.behind', git.behind) : '',
  ].filter(Boolean);
  return parts.length > 0 ? parts.join(', ') : t('git.clean');
}

const fetchText = (git: GitStatus) =>
  git.lastFetch ? t('git.fetched', new Date(git.lastFetch).toLocaleString('en')) : t('git.never_fetched');

export function Projects({ onOpen }: { onOpen: (project: Project) => void }) {
  const [state, setState] = useState<AppState | null>(null);
  const [projects, setProjects] = useState<ProjectSummary[] | null>(null);
  const [problems, setProblems] = useState<Issue[]>([]);
  const [dialog, setDialog] = useState<'folder' | 'new' | null>(null);
  const [blocked, setBlocked] = useState<{ project: ProjectSummary; issues: Issue[]; git: GitStatus } | null>(null);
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
            <div className="table-scroll">
              <table className="project-table">
                <thead>
                  <tr>
                    <th>{t('projects.name')}</th>
                    <th>{t('projects.folder')}</th>
                    <th>{t('projects.version')}</th>
                    <th>{t('projects.branch')}</th>
                    <th>{t('projects.git')}</th>
                    <th aria-label={t('projects.open')} />
                  </tr>
                </thead>
                <tbody>
                  {projects.map((project) => (
                    <tr key={project.directory}>
                      <td>
                        <strong>{project.name ?? project.folder}</strong>
                        {project.errors.map((issue, index) => (
                          <p key={index} className="problem">
                            {issueText(issue)}
                          </p>
                        ))}
                      </td>
                      <td>
                        <code>{project.folder}</code>
                      </td>
                      <td>{project.version}</td>
                      <td>{project.git.branch}</td>
                      <td>
                        <span className={`git ${project.git.decision}`}>{gitText(project.git)}</span>
                        {project.git.result === 'ok' && <p className="hint">{fetchText(project.git)}</p>}
                      </td>
                      <td>
                        <button
                          type="button"
                          disabled={opening || project.errors.length > 0}
                          aria-label={`${t('projects.open')} ${project.name ?? project.folder}`}
                          onClick={() => void open(project, false)}
                        >
                          {t('projects.open')}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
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
        <NewProject
          parent={state.root}
          onClose={() => setDialog(null)}
          onCreated={() => {
            setDialog(null);
            void load();
          }}
        />
      )}
      {blocked && (
        <Dialog
          title={blocked.project.name ?? blocked.project.folder}
          onClose={() => setBlocked(null)}
          actions={
            blocked.git.decision === 'confirm' && (
              <button type="button" className="primary" disabled={opening} onClick={() => void open(blocked.project, true)}>
                {t('projects.open_anyway')}
              </button>
            )
          }
        >
          {blocked.issues.map((issue, index) => (
            <p key={index}>{issueText(issue)}</p>
          ))}
          {blocked.git.behind > 0 && <p>{t('git.behind_text', blocked.git.behind)}</p>}
          <Files title={t('projects.conflict_files')} files={blocked.git.conflicts} />
          <Files title={t('projects.changed_files')} files={blocked.git.changed} />
        </Dialog>
      )}
    </main>
  );
}

function Files({ title, files }: { title: string; files: string[] | null }) {
  return !files?.length ? null : (
    <>
      <p>{title}</p>
      <ul className="files">
        {files.map((file) => (
          <li key={file}>
            <code>{file}</code>
          </li>
        ))}
      </ul>
    </>
  );
}

function NewProject({ parent, onClose, onCreated }: { parent: string; onClose: () => void; onCreated: () => void }) {
  const [name, setName] = useState('');
  const [folder, setFolder] = useState<string | null>(null);
  const [problems, setProblems] = useState<Issue[]>([]);
  const suggested = name.trim().toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');

  const create = async () => {
    try {
      await api.create(parent, folder ?? suggested, name.trim());
      onCreated();
    } catch (error) {
      setProblems(toIssues(error));
    }
  };

  return (
    <Dialog
      title={t('projects.new')}
      onClose={onClose}
      actions={
        <button type="submit" form="new-project" className="primary">
          {t('action.create')}
        </button>
      }
    >
      <form
        id="new-project"
        onSubmit={(event) => {
          event.preventDefault();
          void create();
        }}
      >
        <label>
          {t('projects.new_name')}
          <input autoFocus value={name} onChange={(event) => setName(event.target.value)} />
        </label>
        <label>
          {t('projects.new_folder')}
          <input value={folder ?? suggested} onChange={(event) => setFolder(event.target.value)} />
        </label>
        <p className="hint">{t('projects.new_location', parent)}</p>
        <Problems issues={problems} />
      </form>
    </Dialog>
  );
}
