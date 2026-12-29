import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { ApiError, api, toIssues } from '../api/client';
import type { Check, Draft, Issue, Project } from '../api/types';
import type { Edit } from '../model/draft';

const checkDelay = 150;
const retryDelay = 2000;
const historyLimit = 200;

/**
 * Holds the edited draft. After each edit the server completes and checks it:
 * it assigns numbers, retires deleted members and reports problems.
 */
export function useDraft(initial: Project) {
  const [project, setProject] = useState(initial);
  const [draft, setDraft] = useState(initial.check.draft);
  const [check, setCheck] = useState<Check>(initial.check);
  const [past, setPast] = useState<Draft[]>([]);
  const [future, setFuture] = useState<Draft[]>([]);
  const [problems, setProblems] = useState<Issue[]>([]);
  const latest = useRef(draft);
  const checked = useRef(draft);
  const edits = useRef(0);

  const show = useCallback((next: Draft) => {
    latest.current = next;
    setDraft(next);
  }, []);

  useEffect(() => {
    if (draft === checked.current) {
      return;
    }
    let current = true;
    let timer = setTimeout(run, checkDelay);
    async function run() {
      try {
        const result = await api.check(draft);
        // Ignore the answer if the user continued to edit in the meantime.
        if (latest.current === draft) {
          checked.current = result.draft;
          show(result.draft);
          setCheck(result);
          setProblems([]);
        }
      } catch (error) {
        setProblems(toIssues(error));
        // Without an answer there is nothing to show, and Save stays disabled, so ask again.
        if (current && error instanceof ApiError && error.has('server.unreachable')) {
          timer = setTimeout(run, retryDelay);
        }
      }
    }
    return () => {
      current = false;
      clearTimeout(timer);
    };
  }, [draft, show]);

  const edit = useCallback<Edit>(
    (change) => {
      const before = latest.current;
      const next = change(before);
      if (next !== before) {
        edits.current++;
        setPast((list) => [...list.slice(1 - historyLimit), before]);
        setFuture([]);
        show(next);
      }
    },
    [show],
  );

  const undo = useCallback(() => {
    const previous = past.at(-1);
    if (previous) {
      edits.current++;
      setPast(past.slice(0, -1));
      setFuture([latest.current, ...future]);
      show(previous);
    }
  }, [past, future, show]);

  const redo = useCallback(() => {
    const [next, ...rest] = future;
    if (next) {
      edits.current++;
      setFuture(rest);
      setPast([...past, latest.current]);
      show(next);
    }
  }, [past, future, show]);

  /** Shows a project that was just loaded or saved. */
  const replace = useCallback(
    (next: Project) => {
      setProject(next);
      setCheck(next.check);
      setProblems([]);
      checked.current = next.check.draft;
      show(next.check.draft);
    },
    [show],
  );

  /**
   * Call this when a draft is sent to be saved, and the result with the answer.
   * Edits that the user makes in between stay, with their history.
   */
  const beginSave = useCallback(() => {
    const sent = edits.current;
    return (next: Project) => {
      if (edits.current === sent) {
        replace(next);
      } else {
        setProject(next);
        setProblems([]);
        // A copy, so that the server checks the draft again, against the new project.
        show({ ...latest.current });
      }
    };
  }, [replace, show]);

  const saved = useMemo(() => JSON.stringify(project.check.draft), [project]);
  const dirty = useMemo(() => JSON.stringify(draft) !== saved, [draft, saved]);

  return {
    project, draft, check, problems, dirty,
    /** True until the server has checked the last edit. */
    pending: draft !== check.draft,
    canUndo: past.length > 0,
    canRedo: future.length > 0,
    edit, undo, redo, replace, beginSave, setProblems,
  };
}

export type DraftModel = ReturnType<typeof useDraft>;
