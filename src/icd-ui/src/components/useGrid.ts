import { type KeyboardEvent, useCallback, useEffect, useRef, useState } from 'react';

interface GridActions {
  rows: number;
  onMove: (from: number, to: number) => void;
  onDelete: (row: number) => void;
  onAppend: () => void;
}

/**
 * Keyboard use of a table with one input per cell. Each input has `data-row` and `data-column`.
 * See docs/ux/editor.md for the keys.
 */
export function useGrid({ rows, onMove, onDelete, onAppend }: GridActions) {
  const ref = useRef<HTMLTableElement>(null);
  const [target, setTarget] = useState<{ row: number; column: string } | null>(null);

  // The target row can be new, so wait until it is on the screen.
  useEffect(() => {
    if (target) {
      const cell = ref.current?.querySelector<HTMLElement>(`[data-row="${target.row}"][data-column="${target.column}"]`);
      cell?.focus();
      if (cell instanceof HTMLInputElement && cell.type === 'text') {
        // A name that is only started continues at its end.
        if (cell.dataset.caret === 'end') {
          cell.setSelectionRange(cell.value.length, cell.value.length);
        } else {
          cell.select();
        }
      }
      setTarget(null);
    }
  }, [target]);

  const focus = useCallback((row: number, column: string) => setTarget({ row, column }), []);

  const onKeyDown = (event: KeyboardEvent) => {
    const cell = (event.target as HTMLElement).closest<HTMLElement>('[data-column]');
    if (!cell || event.nativeEvent.isComposing) {
      return;
    }
    const row = Number(cell.dataset.row);
    const column = cell.dataset.column!;
    const step = event.key === 'ArrowUp' ? -1 : event.key === 'ArrowDown' ? 1 : 0;
    const go = (action: () => void) => {
      event.preventDefault();
      // Accept the text of the cell before the rows change.
      cell.blur();
      action();
    };

    if (step !== 0 && event.altKey) {
      if (row + step >= 0 && row + step < rows) {
        go(() => {
          onMove(row, row + step);
          focus(row + step, column);
        });
      }
    } else if (step !== 0 && cell.tagName === 'INPUT' && cell.getAttribute('aria-expanded') !== 'true') {
      if (row + step >= 0 && row + step < rows) {
        go(() => focus(row + step, column));
      }
    } else if (event.key === 'Enter' && cell.tagName !== 'SELECT') {
      go(() => {
        if (row === rows - 1) {
          onAppend();
          focus(rows, 'name');
        } else {
          focus(row + 1, column);
        }
      });
    } else if (event.key === 'Delete' && event.ctrlKey) {
      go(() => {
        onDelete(row);
        focus(Math.max(0, Math.min(row, rows - 2)), column);
      });
    }
  };

  return { ref, focus, onKeyDown };
}
