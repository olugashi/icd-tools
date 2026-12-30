import { useEffect, useState } from 'react';
import { api, toIssues } from '../api/client';
import type { Change, Check, Comparison, DocumentResult, Draft, Impact, Issue } from '../api/types';
import { t, type TextKey } from '../texts';
import { Problems } from './common';
import { FolderDialog } from './FolderDialog';

interface ChangesPanelProps {
  draft: Draft;
  check: Check;
  /** The published version, or null. */
  version: string | null;
  /** The reason why publishing is not possible now. */
  blocked: string | null;
  busy: boolean;
  onPublish: (version: string) => Promise<void>;
}

export function ChangesPanel({ draft, check, version, blocked, busy, onPublish }: ChangesPanelProps) {
  const [next, setNext] = useState(check.suggestedVersion);
  const [other, setOther] = useState<string | null>(null);
  const [comparison, setComparison] = useState<Comparison | null>(null);
  const [choosing, setChoosing] = useState(false);
  const [problems, setProblems] = useState<Issue[]>([]);
  const [done, setDone] = useState<string | null>(null);
  const [publishing, setPublishing] = useState(false);
  const [creating, setCreating] = useState(false);
  const [documents, setDocuments] = useState<DocumentResult | null>(null);
  useEffect(() => setNext(check.suggestedVersion), [check.suggestedVersion]);
  useEffect(() => {
    if (check.changes.length > 0) {
      setDone(null);
      setDocuments(null);
    }
  }, [check.changes.length]);

  // Keep the comparison with another project up to date while the user edits.
  useEffect(() => {
    if (!other) {
      setComparison(null);
      return;
    }
    let current = true;
    api.compare(draft, other).then(
      (result) => {
        if (current) {
          setComparison(result);
          setProblems([]);
        }
      },
      (error) => {
        if (current) {
          setOther(null);
          setProblems(toIssues(error));
        }
      },
    );
    return () => {
      current = false;
    };
  }, [draft, other]);

  const createDocuments = async () => {
    setCreating(true);
    setDocuments(null);
    setProblems([]);
    try {
      setDocuments(await api.createDocuments());
    } catch (error) {
      setProblems(toIssues(error));
    } finally {
      setCreating(false);
    }
  };

  const publish = async () => {
    setPublishing(true);
    setDone(null);
    setDocuments(null);
    try {
      await onPublish(next.trim());
      setDone(next.trim());
      // The version stays published if this fails.
      void createDocuments();
    } catch (error) {
      setProblems(toIssues(error));
    } finally {
      setPublishing(false);
    }
  };

  const nothing = version !== null && check.changes.length === 0;
  return (
    <>
      <label>
        {t('changes.since')}
        <select
          value={other ? 'other' : 'published'}
          onChange={(event) => (event.target.value === 'other' ? setChoosing(true) : setOther(null))}
        >
          <option value="published">{version ? t('changes.published', version) : t('editor.not_published')}</option>
          <option value="other">{comparison ? `${comparison.name} ${comparison.version}` : t('changes.other')}</option>
        </select>
      </label>
      {other ? (
        comparison && <ChangeList changes={comparison.changes} />
      ) : (
        <>
          {version ? <ChangeList changes={check.changes} /> : <p className="hint">{t('changes.never')}</p>}
          <form
            className="publish"
            onSubmit={(event) => {
              event.preventDefault();
              void publish();
            }}
          >
            {check.changes.some((change) => change.impact === 'breaking') && <p className="problem">{t('publish.breaking')}</p>}
            <label>
              {t('publish.version')}
              <input value={next} onChange={(event) => setNext(event.target.value)} disabled={nothing} />
            </label>
            <button type="submit" className="primary" disabled={blocked !== null || nothing || busy || publishing || creating}>
              {t('publish.action')}
            </button>
            {blocked && !nothing && <p className="hint">{blocked}</p>}
          </form>
          {done && (
            <p className="message success" role="status">
              {t('publish.done', done)}
            </p>
          )}
          {creating && (
            <p className="hint" role="status">
              {t('documents.busy')}
            </p>
          )}
          {documents && version && (
            <p className="message success" role="status">
              {t('documents.done', version, documents.folder)}
            </p>
          )}
          {documents && <Problems issues={documents.warnings} />}
          {version && (
            <button type="button" disabled={busy || publishing || creating} onClick={() => void createDocuments()}>
              {t('documents.create')}
            </button>
          )}
        </>
      )}
      <Problems issues={problems} />
      {choosing && (
        <FolderDialog
          onClose={() => setChoosing(false)}
          onSelect={async (path) => {
            setComparison(await api.compare(draft, path));
            setOther(path);
            setChoosing(false);
          }}
        />
      )}
    </>
  );
}

const impacts: Impact[] = ['breaking', 'addition', 'documentation'];

/** Lists changes in groups, the most important first. */
export function ChangeList({ changes }: { changes: Change[] }) {
  if (changes.length === 0) {
    return <p className="hint">{t('changes.none')}</p>;
  }
  return impacts.map((impact) => {
    const group = changes.filter((change) => change.impact === impact);
    return group.length === 0 ? null : (
      <section key={impact} className="change-group">
        <h3 className={impact}>{t(`impact.${impact}`)}</h3>
        <ul className="issue-list">
          {group.map((change, index) => (
            <li key={index}>
              <strong>{t(`change.${change.code}` as TextKey)}</strong> <code>{change.path}</code>
              {(change.before || change.after) && (
                <p className="values">
                  {change.before && <del>{change.before}</del>}
                  {change.before && change.after && ' → '}
                  {change.after && <ins>{change.after}</ins>}
                </p>
              )}
            </li>
          ))}
        </ul>
      </section>
    );
  });
}
