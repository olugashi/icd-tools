import { useState } from 'react';
import { api, toIssues } from '../api/client';
import type { Issue } from '../api/types';
import { t } from '../texts';
import { Dialog, Problems } from './common';

/** Creates an empty project in the projects folder. */
export function NewProjectDialog({ parent, onClose, onCreated }: { parent: string; onClose: () => void; onCreated: (directory: string) => void }) {
  const [name, setName] = useState('');
  const [folder, setFolder] = useState<string | null>(null);
  const [problems, setProblems] = useState<Issue[]>([]);
  const suggested = name.trim().toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');

  const create = async () => {
    try {
      onCreated((await api.create(parent, folder ?? suggested, name.trim())).path);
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
