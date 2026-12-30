import { useCallback, useEffect, useRef, useState } from 'react';
import { api, toIssues } from '../api/client';
import type { Folder, Issue } from '../api/types';
import { t } from '../texts';
import { Dialog, Problems } from './common';

interface FolderDialogProps {
  start?: string;
  /** The folder can be new, so offer to create one. */
  canCreate?: boolean;
  onSelect: (path: string) => Promise<void>;
  onClose: () => void;
}

/** Chooses a folder on the computer. A web page cannot use the folder dialog of the operating system. */
export function FolderDialog({ start, canCreate = false, onSelect, onClose }: FolderDialogProps) {
  const [folder, setFolder] = useState<Folder | null>(null);
  const [path, setPath] = useState('');
  const [problems, setProblems] = useState<Issue[]>([]);

  /** The name of the folder to create, or null while the user does not create one. */
  const [name, setName] = useState<string | null>(null);

  /** Counts what the user did, so that a late answer does not replace a newer path. */
  const step = useRef(0);

  const show = useCallback(async (request: () => Promise<Folder>) => {
    const current = ++step.current;
    try {
      const next = await request();
      if (current !== step.current) {
        return;
      }
      setFolder(next);
      setPath(next.path);
      setProblems([]);
      setName(null);
    } catch (error) {
      if (current === step.current) {
        setProblems(toIssues(error));
      }
    }
  }, []);
  const go = useCallback((target?: string) => show(() => api.folders(target)), [show]);
  useEffect(() => void go(start), [go, start]);

  return (
    <Dialog
      title={t('folder.title')}
      onClose={onClose}
      actions={
        <button
          type="button"
          className="primary"
          disabled={!folder || path !== folder.path}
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
        <input
          aria-label={t('folder.path')} value={path}
          onChange={(event) => {
            step.current++;
            setPath(event.target.value);
          }}
        />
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
      {canCreate && name === null && (
        <button type="button" className="new-folder" disabled={!folder} onClick={() => setName('')}>
          {t('folder.new')}
        </button>
      )}
      {name !== null && folder && (
        <form
          className="path-form"
          onSubmit={(event) => {
            event.preventDefault();
            void show(() => api.createFolder(folder.path, name));
          }}
        >
          <input
            autoFocus aria-label={t('folder.new_name')} placeholder={t('folder.new_name')} value={name}
            onChange={(event) => setName(event.target.value)}
          />
          <button type="submit" disabled={name.trim() === ''}>
            {t('action.create')}
          </button>
          <button type="button" onClick={() => setName(null)}>
            {t('action.cancel')}
          </button>
        </form>
      )}
    </Dialog>
  );
}
