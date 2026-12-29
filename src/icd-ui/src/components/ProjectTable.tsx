import type { GitStatus, ProjectSummary } from '../api/types';
import { t } from '../texts';
import { IssueTexts } from './common';

function gitText(git: GitStatus): string {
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

interface ProjectTableProps {
  projects: ProjectSummary[];
  opening: boolean;
  onOpen: (project: ProjectSummary) => void;
}

/** Lists the projects with their version and Git state. */
export function ProjectTable({ projects, opening, onOpen }: ProjectTableProps) {
  return (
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
                <IssueTexts issues={project.errors} />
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
                  onClick={() => onOpen(project)}
                >
                  {t('projects.open')}
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
