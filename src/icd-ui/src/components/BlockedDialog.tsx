import type { GitStatus, Issue, ProjectSummary } from '../api/types';
import { issueText, t } from '../texts';
import { Dialog } from './common';

/** A project that does not open because of its Git state. */
export interface Blocked {
  project: ProjectSummary;
  issues: Issue[];
  git: GitStatus;
}

interface BlockedDialogProps {
  blocked: Blocked;
  opening: boolean;
  onClose: () => void;
  onOpen: () => void;
}

/** Explains the Git state. The user can continue if the server only needs a confirmation. */
export function BlockedDialog({ blocked: { project, issues, git }, opening, onClose, onOpen }: BlockedDialogProps) {
  return (
    <Dialog
      title={project.name ?? project.folder}
      onClose={onClose}
      actions={
        git.decision === 'confirm' && (
          <button type="button" className="primary" disabled={opening} onClick={onOpen}>
            {t('projects.open_anyway')}
          </button>
        )
      }
    >
      {issues.map((issue, index) => (
        <p key={index}>{issueText(issue)}</p>
      ))}
      {git.behind > 0 && <p>{t('git.behind_text', git.behind)}</p>}
      <Files title={t('projects.conflict_files')} files={git.conflicts} />
      <Files title={t('projects.changed_files')} files={git.changed} />
    </Dialog>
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
