import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { api, toIssues } from '../api/client';
import type { Check, Draft, Issue, Project } from '../api/types';
import type { Edit } from '../model/draft';

const checkDelay = 150;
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

  const show = useCallback((next: Draft) => {
    latest.current = next;
    setDraft(next);
  }, []);

  useEffect(() => {
    if (draft === checked.current) {
      return;
    }
    const timer = setTimeout(async () => {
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
      }
    }, checkDelay);
    return () => clearTimeout(timer);
  }, [draft, show]);

  const edit = useCallback<Edit>(
    (change) => {
      const before = latest.current;
      const next = change(before);
      if (next !== before) {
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
      setPast(past.slice(0, -1));
      setFuture([latest.current, ...future]);
      show(previous);
    }
  }, [past, future, show]);

  const redo = useCallback(() => {
    const [next, ...rest] = future;
    if (next) {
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

  const saved = useMemo(() => JSON.stringify(project.check.draft), [project]);
  const dirty = useMemo(() => JSON.stringify(draft) !== saved, [draft, saved]);

  return {
    project, draft, check, problems, dirty,
    /** True until the server has checked the last edit. */
    pending: draft !== check.draft,
    canUndo: past.length > 0,
    canRedo: future.length > 0,
    edit, undo, redo, replace, setProblems,
  };
}

export type DraftModel = ReturnType<typeof useDraft>;
