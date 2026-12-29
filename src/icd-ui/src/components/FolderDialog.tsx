import { useCallback, useEffect, useState } from 'react';
import { api } from '../api/client';
import type { Folder, Issue } from '../api/types';
import { t } from '../texts';
import { Dialog, Problems, toIssues } from './common';

interface FolderDialogProps {
  start?: string;
  onSelect: (path: string) => Promise<void>;
  onClose: () => void;
}

/** Chooses a folder on the computer. A web page cannot use the folder dialog of the operating system. */
export function FolderDialog({ start, onSelect, onClose }: FolderDialogProps) {
  const [folder, setFolder] = useState<Folder | null>(null);
  const [path, setPath] = useState('');
  const [problems, setProblems] = useState<Issue[]>([]);

  const go = useCallback(async (target?: string) => {
    try {
      const next = await api.folders(target);
      setFolder(next);
      setPath(next.path);
      setProblems([]);
    } catch (error) {
      setProblems(toIssues(error));
    }
  }, []);
  useEffect(() => void go(start), [go, start]);

  return (
    <Dialog
      title={t('folder.title')}
      onClose={onClose}
      actions={
        <button
          type="button"
          className="primary"
          disabled={!folder}
          onClick={() => onSelect(folder!.path).catch((error) => setProblems(toIssues(error)))}
        >
          {t('folder.select')}
        </button>
      }
    >
      <form
        className="path-form"
        onSubmit={(event) => {
          event.preventDefault();
          void go(path);
        }}
      >
        <input aria-label={t('folder.path')} value={path} onChange={(event) => setPath(event.target.value)} />
        <button type="submit">{t('folder.go')}</button>
        <button type="button" disabled={!folder?.parent} onClick={() => void go(folder!.parent!)}>
          {t('action.up')}
        </button>
      </form>
      <Problems issues={problems} />
      <ul className="folders">
        {folder?.folders.map((item) => (
          <li key={item}>
            <button type="button" onClick={() => void go(item)}>
              {item.split(/[\\/]/).filter(Boolean).at(-1)}
            </button>
          </li>
        ))}
        {folder?.folders.length === 0 && <li className="hint">{t('folder.empty')}</li>}
      </ul>
    </Dialog>
  );
}
