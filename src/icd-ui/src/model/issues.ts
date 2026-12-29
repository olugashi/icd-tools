import type { Issue } from '../api/types';
import { elementPathOf, type Path } from './draft';

/** The issues of a module, message or enum and of its properties, but not of the elements inside it. */
export const issuesIn = (issues: Issue[], path: Path) => issues.filter((issue) => elementPathOf(issue.location) === path);

/** The issues of one property. */
export const issuesOf = (issues: Issue[], path: Path, property: string) =>
  issues.filter((issue) => issue.location === `${path}/${property}`);

/** True if one of the issues belongs to the column of a table row. */
export const concerns = (issues: Issue[], column: string) => issues.some((issue) => issue.location.endsWith(`/${column}`));

/** Groups the issues of a list, such as `modules/0/messages/1/fields`, by the row that they belong to. */
export function issuesByRow(issues: Issue[], list: Path): Map<number, Issue[]> {
  const result = new Map<number, Issue[]>();
  for (const issue of issues) {
    const row = issue.location.startsWith(`${list}/`) ? /^\d+/.exec(issue.location.slice(list.length + 1)) : null;
    if (row) {
      result.set(Number(row[0]), [...(result.get(Number(row[0])) ?? []), issue]);
    }
  }
  return result;
}

/** True for a file in the project folder that `icd.json` does not list. The tree offers to add it. */
export const isUnlisted = (issue: Issue) => issue.code === 'project.module_unlisted';
