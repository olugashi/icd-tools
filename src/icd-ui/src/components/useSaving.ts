import { useCallback, useEffect, useState } from 'react';
import { ApiError, api, toIssues } from '../api/client';
import type { Change, Project } from '../api/types';
import type { DraftModel } from './useDraft';

/** The files changed on disk after the project was opened. */
export interface Conflict {
  disk: Project;
  /** The changes from the disk to the draft. */
  changes: Change[];
}

/**
 * Runs the actions that write the project, and shows why one failed.
 * If the files changed on disk, nothing is written until the user decides.
 * @param onBlocked Called when the user wants to save a draft that has errors.
 */
export function useSaving(model: DraftModel, onBlocked: () => void) {
  const { project, draft, check, dirty, pending, problems, beginSave, setProblems } = model;
  const [busy, setBusy] = useState(false);
  const [conflict, setConflict] = useState<Conflict | null>(null);
  const hasErrors = check.errors.length > 0;
  const canSave = dirty && !hasErrors && !pending && !busy;

  const run = useCallback(
    async (action: () => Promise<void>) => {
      setBusy(true);
      try {
        await action();
      } catch (error) {
        setProblems(toIssues(error));
      } finally {
        setBusy(false);
      }
    },
    [setProblems],
  );

  /** Saves the draft. Returns null if the user must first decide about a conflict. */
  const write = useCallback(async (): Promise<Project | null> => {
    try {
      const finishSave = beginSave();
      const saved = await api.save(draft, project.revision);
      finishSave(saved);
      return saved;
    } catch (error) {
      if (!(error instanceof ApiError && error.has('project.changed_on_disk'))) {
        throw error;
      }
      const disk = await api.reload();
      const { changes } = await api.compare(draft, project.directory);
      setConflict({ disk, changes });
      return null;
    }
  }, [beginSave, draft, project]);

  const save = useCallback(
    () =>
      run(async () => {
        await write();
      }),
    [run, write],
  );

  const overwrite = ({ disk }: Conflict) =>
    run(async () => {
      setConflict(null);
      const finishSave = beginSave();
      finishSave(await api.save(draft, disk.revision));
    });

  // The draft can contain an edit that the server has not checked. Save when the answer is there.
  const [requested, setRequested] = useState(false);
  useEffect(() => {
    if (requested && !busy && (!pending || problems.length > 0)) {
      setRequested(false);
      if (canSave) {
        void save();
      } else if (hasErrors) {
        onBlocked();
      }
    }
  }, [requested, busy, pending, problems, canSave, hasErrors, save, onBlocked]);
  const saveWhenChecked = useCallback(() => setRequested(true), []);

  return { busy, canSave, hasErrors, conflict, run, write, save, saveWhenChecked, overwrite, dismissConflict: () => setConflict(null) };
}
