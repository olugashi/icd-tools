import type { ProjectSummary } from '../api/types';
import { t } from '../texts';
import { IssueTexts } from './common';

interface ProjectTableProps {
  projects: ProjectSummary[];
  opening: boolean;
  onOpen: (project: ProjectSummary) => void;
}

/** Lists the projects with their version. */
export function ProjectTable({ projects, opening, onOpen }: ProjectTableProps) {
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
            <tr key={project.directory}>
              <td>
                <strong>{project.name ?? project.folder}</strong>
                <IssueTexts issues={project.errors} />
              </td>
              <td>
                <code>{project.folder}</code>
              </td>
              <td>{project.version}</td>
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
