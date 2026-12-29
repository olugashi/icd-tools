import { useEffect } from 'react';

interface Shortcuts {
  onSave: () => void;
  onUndo: () => void;
  onRedo: () => void;
}

function actionOf(event: KeyboardEvent): keyof Shortcuts | null {
  switch (event.key.toLowerCase()) {
    case 's':
      return 'onSave';
    case 'y':
      return 'onRedo';
    case 'z':
      return event.shiftKey ? 'onRedo' : 'onUndo';
    default:
      return null;
  }
}

/** Ctrl or Cmd with S, Z and Y, for the whole page. An open dialog switches them off. */
export function useShortcuts({ onSave, onUndo, onRedo }: Shortcuts) {
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (!(event.ctrlKey || event.metaKey) || document.querySelector('dialog[open]')) {
        return;
      }
      const action = actionOf(event);
      if (!action) {
        return;
      }
      // While a cell contains text that is not accepted yet, undo belongs to the cell.
      const active = document.activeElement as HTMLElement | null;
      if (action !== 'onSave' && active?.dataset.uncommitted !== undefined) {
        return;
      }
      event.preventDefault();
      if (action === 'onSave') {
        // Accept the text of the cell first.
        active?.blur();
        active?.focus();
      }
      ({ onSave, onUndo, onRedo })[action]();
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [onSave, onUndo, onRedo]);
}

/** Lets the browser ask before the page closes. */
export function useLeaveWarning(active: boolean) {
  useEffect(() => {
    if (!active) {
      return;
    }
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [active]);
}
