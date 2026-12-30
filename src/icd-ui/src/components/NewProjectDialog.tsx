import { useState } from 'react';
import { api, toIssues } from '../api/client';
import type { Issue } from '../api/types';
import { t } from '../texts';
import { Dialog, Problems } from './common';
import { FolderDialog } from './FolderDialog';

interface NewProjectDialogProps {
  /** Where the choice of a folder starts. */
  start?: string;
  onClose: () => void;
  onCreated: (directory: string) => void;
}

/** Creates a project in a folder that the user chooses. */
export function NewProjectDialog({ start, onClose, onCreated }: NewProjectDialogProps) {
  const [name, setName] = useState('');
  const [folder, setFolder] = useState('');
  const [choosing, setChoosing] = useState(false);
  const [problems, setProblems] = useState<Issue[]>([]);

  const create = async () => {
    try {
      onCreated((await api.create(folder.trim(), name.trim())).path);
    } catch (error) {
      setProblems(toIssues(error));
    }
  };

  return (
    <Dialog
      title={t('projects.new')}
      onClose={onClose}
      actions={
        <button type="submit" form="new-project" className="primary" disabled={!name.trim() || !folder.trim()}>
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
          <input value={folder} onChange={(event) => setFolder(event.target.value)} />
        </label>
        <button type="button" onClick={() => setChoosing(true)}>
          {t('export.choose')}
        </button>
        <p className="hint">{t('projects.new_hint')}</p>
        <Problems issues={problems} />
      </form>
      {choosing && (
        <FolderDialog
          canCreate
          start={folder || start}
          onClose={() => setChoosing(false)}
          onSelect={async (path) => {
            setFolder(path);
            setProblems([]);
            setChoosing(false);
          }}
        />
      )}
    </Dialog>
  );
}
