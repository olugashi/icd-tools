import { useState } from 'react';
import type { Draft, Issue } from '../api/types';
import { findUsages, fullName, type Path } from '../model/draft';
import { t } from '../texts';
import { ChangeList } from './ChangesPanel';
import { Dialog, Problems } from './common';
import type { Conflict } from './useSaving';

/** Asks before unsaved changes are lost. */
export function CloseDialog({ onClose, onDiscard }: { onClose: () => void; onDiscard: () => void }) {
  return (
    <Dialog
      title={t('editor.close')}
      onClose={onClose}
      actions={
        <button type="button" className="danger" onClick={onDiscard}>
          {t('editor.discard')}
        </button>
      }
    >
      <p>{t('editor.close_unsaved')}</p>
    </Dialog>
  );
}

interface ConflictDialogProps {
  conflict: Conflict;
  busy: boolean;
  onClose: () => void;
  onLoad: () => void;
  onOverwrite: () => void;
}

/** Lets the user choose between the files on disk and the draft. */
export function ConflictDialog({ conflict, busy, onClose, onLoad, onOverwrite }: ConflictDialogProps) {
  return (
    <Dialog
      title={t('conflict.title')}
      onClose={onClose}
      actions={
        <>
          <button type="button" onClick={onLoad}>
            {t('conflict.load')}
          </button>
          <button type="button" className="danger" disabled={busy} onClick={onOverwrite}>
            {t('conflict.save')}
          </button>
        </>
      }
    >
      <p>{t('conflict.text')}</p>
      <ChangeList changes={conflict.changes} />
    </Dialog>
  );
}

export function NewModuleDialog({ used, onClose, onCreate }: { used: string[]; onClose: () => void; onCreate: (name: string) => void }) {
  const [name, setName] = useState('');
  const [issues, setIssues] = useState<Issue[]>([]);
  return (
    <Dialog
      title={t('module.new')}
      onClose={onClose}
      actions={
        <button type="submit" form="new-module" className="primary">
          {t('action.create')}
        </button>
      }
    >
      <form
        id="new-module"
        onSubmit={(event) => {
          event.preventDefault();
          const code = !/^[a-z][a-z0-9_]*$/.test(name) ? 'module.name_invalid' : used.includes(name) ? 'name.duplicate' : null;
          if (code) {
            setIssues([{ code, location: '', parameters: [name] }]);
          } else {
            onCreate(name);
          }
        }}
      >
        <label>
          {t('module.name')}
          <input autoFocus value={name} onChange={(event) => setName(event.target.value.trim())} />
        </label>
        <p className="hint">{t('module.name_hint')}</p>
        <Problems issues={issues} />
      </form>
    </Dialog>
  );
}

/** Names the fields that still use an element before it is deleted. */
export function DeleteDialog({ draft, path, onClose, onDelete }: { draft: Draft; path: Path; onClose: () => void; onDelete: () => void }) {
  const name = fullName(draft, path);
  const usages = findUsages(draft, name);
  return (
    <Dialog
      title={t('delete.title', name)}
      onClose={onClose}
      actions={
        <button type="button" className="danger" onClick={onDelete}>
          {t('action.delete')}
        </button>
      }
    >
      {path.split('/').length === 2 && <p>{t('delete.module')}</p>}
      {usages.length > 0 && (
        <>
          <p>{t('delete.used')}</p>
          <ul className="files">
            {usages.map((usage) => (
              <li key={usage.label}>
                <code>{usage.label}</code>
              </li>
            ))}
          </ul>
        </>
      )}
    </Dialog>
  );
}
