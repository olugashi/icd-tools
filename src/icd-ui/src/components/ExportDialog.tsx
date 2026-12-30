import { useEffect, useState } from 'react';
import { api, toIssues } from '../api/client';
import type { ExportOptions, Issue } from '../api/types';
import { t } from '../texts';
import { Dialog, Problems } from './common';
import { FolderDialog } from './FolderDialog';

/** Writes projects that build packages for programs, such as a NuGet package. */
export function ExportDialog({ pending, onClose }: { /** There are changes that are not published. */ pending: boolean; onClose: () => void }) {
  const [options, setOptions] = useState<ExportOptions | null>(null);
  const [folder, setFolder] = useState('');
  const [selected, setSelected] = useState<string[]>([]);
  const [choosing, setChoosing] = useState(false);
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState<string | null>(null);
  const [problems, setProblems] = useState<Issue[]>([]);

  useEffect(() => {
    api.exportOptions().then(
      (result) => {
        setOptions(result);
        setFolder(result.folder ?? '');
        setSelected(result.languages.map((language) => language.id));
      },
      (error) => setProblems(toIssues(error)),
    );
  }, []);

  const start = async () => {
    setBusy(true);
    setDone(null);
    try {
      setDone((await api.export(folder, selected)).folder);
      setProblems([]);
    } catch (error) {
      setProblems(toIssues(error));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog
      title={t('export.title')}
      cancel={t('action.close')}
      onClose={onClose}
      actions={
        <button
          type="button" className="primary" disabled={!options || !folder || selected.length === 0 || busy}
          onClick={() => void start()}
        >
          {t('export.action')}
        </button>
      }
    >
      {options && (
        <>
          <p>{t('export.intro', options.version)}</p>
          {pending && <p className="hint warning">{t('export.pending', options.version)}</p>}
          <div>
            {options.languages.map(({ id, name, package: packageName }) => (
              <label key={id} className="check">
                <input
                  type="checkbox" checked={selected.includes(id)}
                  onChange={(event) =>
                    setSelected(event.target.checked ? [...selected, id] : selected.filter((other) => other !== id))
                  }
                />
                <span>
                  {name} <code>{packageName}</code>
                </span>
              </label>
            ))}
          </div>
          <div className="export-folder">
            <div>
              <span className="label">{t('export.folder')}</span>
              <code>{folder || t('export.no_folder')}</code>
            </div>
            <button type="button" onClick={() => setChoosing(true)}>
              {t('export.choose')}
            </button>
          </div>
        </>
      )}
      <Problems issues={problems} />
      {done && (
        <p className="message success" role="status">
          {t('export.done', done)}
        </p>
      )}
      {choosing && (
        <FolderDialog
          canCreate
          start={folder || undefined}
          onClose={() => setChoosing(false)}
          onSelect={async (path) => {
            setFolder(path);
            setDone(null);
            setProblems([]);
            setChoosing(false);
          }}
        />
      )}
    </Dialog>
  );
}
