import type { Draft, Issue } from '../api/types';
import { fullName } from '../model/draft';
import { issueText, t } from '../texts';

interface ProblemsPanelProps {
  draft: Draft;
  errors: Issue[];
  warnings: Issue[];
  /** Warnings from the last time the files were read. */
  loadWarnings: Issue[];
  onSelect: (issue: Issue) => void;
}

export function ProblemsPanel({ draft, errors, warnings, loadWarnings, onSelect }: ProblemsPanelProps) {
  if (errors.length + warnings.length + loadWarnings.length === 0) {
    return <p className="hint">{t('problems.none')}</p>;
  }

  const place = (issue: Issue) => {
    const parts = issue.location.split('/');
    // The last part is a property, except when the issue belongs to a whole module.
    const element = parts.slice(0, parts.length - (parts.length % 2)).join('/');
    return parts[0] === 'modules' ? fullName(draft, element) : draft.name;
  };
  const list = (issues: Issue[]) => (
    <ul className="issue-list">
      {issues.map((issue, index) => (
        <li key={index}>
          <button type="button" className="link" onClick={() => onSelect(issue)}>
            {place(issue)}
          </button>
          <p>{issueText(issue)}</p>
        </li>
      ))}
    </ul>
  );

  return (
    <>
      {errors.length > 0 && (
        <section>
          <h3 className="breaking">{t('problems.errors')}</h3>
          {list(errors)}
        </section>
      )}
      {warnings.length + loadWarnings.length > 0 && (
        <section>
          <h3>{t('problems.warnings')}</h3>
          {list(warnings)}
          <ul className="issue-list">
            {loadWarnings.map((issue, index) => (
              <li key={index}>
                <p>{issueText(issue)}</p>
              </li>
            ))}
          </ul>
        </section>
      )}
    </>
  );
}
