import type { Issue } from '../api/types';
import { t } from '../texts';
import { IssueTexts } from './common';

interface RowActionsProps {
  index: number;
  last: boolean;
  onMove: (from: number, to: number) => void;
  onDelete: (index: number) => void;
}

/** The buttons of a table row. The keyboard has its own keys for them, see `useGrid`. */
export function RowActions({ index, last, onMove, onDelete }: RowActionsProps) {
  return (
    <td className="actions">
      <button type="button" tabIndex={-1} disabled={index === 0} aria-label={t('field.move_up', index + 1)} onClick={() => onMove(index, index - 1)}>
        ↑
      </button>
      <button type="button" tabIndex={-1} disabled={last} aria-label={t('field.move_down', index + 1)} onClick={() => onMove(index, index + 1)}>
        ↓
      </button>
      <button type="button" tabIndex={-1} aria-label={t('field.delete', index + 1)} onClick={() => onDelete(index)}>
        ×
      </button>
    </td>
  );
}

/** Shows the issues of a table row in a row below it. The cells refer to it with `id`. */
export function RowIssues({ issues, id, columns }: { issues: Issue[]; id: string; columns: number }) {
  return issues.length === 0 ? null : (
    <tr className="row-issues">
      <td />
      <td colSpan={columns} id={id}>
        <IssueTexts issues={issues} />
      </td>
    </tr>
  );
}
