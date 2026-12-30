import type { ProjectSummary } from '../api/types';
import { t } from '../texts';
import { IssueTexts } from './common';

interface ProjectTableProps {
  projects: ProjectSummary[];
  opening: boolean;
  onOpen: (project: ProjectSummary) => void;
  onRemove: (project: ProjectSummary, removed: boolean) => void;
}

/** Lists the projects with their version. */
export function ProjectTable({ projects, opening, onOpen, onRemove }: ProjectTableProps) {
  return (
    <div className="table-scroll">
      <table className="project-table">
        <thead>
          <tr>
            <th>{t('projects.name')}</th>
            <th>{t('projects.folder')}</th>
            <th>{t('projects.version')}</th>
            <th aria-label={t('projects.open')} />
          </tr>
        </thead>
        <tbody>
          {projects.map((project) => (
            <tr key={project.directory} className={project.removed ? 'removed' : undefined}>
              <td>
                <strong>{project.name ?? project.folder}</strong>
                <IssueTexts issues={project.errors} />
              </td>
              <td>
                <code>{project.folder}</code>
              </td>
              <td>{project.version}</td>
              <td className="buttons">
                <button
                  type="button"
                  disabled={opening || project.errors.length > 0}
                  aria-label={`${t('projects.open')} ${project.name ?? project.folder}`}
                  onClick={() => onOpen(project)}
                >
                  {t('projects.open')}
                </button>
                <button
                  type="button"
                  aria-label={`${t(project.removed ? 'projects.restore' : 'projects.remove')} ${project.name ?? project.folder}`}
                  onClick={() => onRemove(project, !project.removed)}
                >
                  {t(project.removed ? 'projects.restore' : 'projects.remove')}
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
