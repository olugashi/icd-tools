import { memo, useId } from 'react';
import type { Cardinality, Field, Issue } from '../api/types';
import { type Column, columns, parseNumber, type TypeNames } from '../model/fieldTypes';
import { concerns } from '../model/issues';
import { t } from '../texts';
import { TextInput } from './common';
import { RowActions, RowIssues } from './gridParts';
import { TypeInput } from './TypeInput';

interface FieldRowProps {
  field: Field;
  index: number;
  last: boolean;
  selected: boolean;
  types: TypeNames;
  module: string;
  issues: Issue[];
  onCell: (column: Column, text: string) => void;
  onInspect: (index: number, focus: boolean) => void;
  onMove: (from: number, to: number) => void;
  onDelete: (index: number) => void;
}

/** One field in the table. The callbacks are ignored, because they always act on the latest draft. */
export const FieldRow = memo(
  function FieldRow({ field, index, last, selected, types, module, issues, onCell, onInspect, onMove, onDelete }: FieldRowProps) {
    const id = useId();
    const values: Record<Exclude<Column, 'cardinality' | 'type'>, string> = {
      name: field.name,
      unit: field.unit,
      min: field.min?.toString() ?? '',
      max: field.max?.toString() ?? '',
      comment: field.comment.replaceAll('\n', ' '),
    };
    return (
      <>
        <tr className={selected ? 'selected' : undefined}>
          <td className="number">{field.number ?? '…'}</td>
          {columns.map((column) => {
            const label = t('field.cell', t(`field.${column}`), index + 1);
            const data = { 'data-row': index, 'data-column': column };
            const invalid = concerns(issues, column);
            return (
              <td key={column} className={column}>
                {column === 'cardinality' ? (
                  <select
                    aria-label={label} value={field.cardinality} {...data}
                    onChange={(event) => onCell(column, event.target.value)}
                  >
                    {(['single', 'optional', 'list', 'map'] satisfies Cardinality[]).map((value) => (
                      <option key={value} value={value}>
                        {t(`cardinality.${value}`)}
                      </option>
                    ))}
                  </select>
                ) : column === 'type' ? (
                  <TypeInput
                    value={field.type} label={label} types={types} module={module} invalid={invalid} data={data}
                    describedBy={invalid ? id : undefined} onCommit={(text) => onCell(column, text)}
                    onInspect={(focus) => onInspect(index, focus)}
                  />
                ) : (
                  <TextInput
                    value={values[column]} label={label} invalid={invalid} data={data} describedBy={invalid ? id : undefined}
                    check={
                      column === 'min' || column === 'max'
                        ? (text) => (parseNumber(text) === undefined ? t('field.not_number') : null)
                        : undefined
                    }
                    onCommit={(text) => onCell(column, text)}
                  />
                )}
              </td>
            );
          })}
          <RowActions index={index} last={last} onMove={onMove} onDelete={onDelete} />
        </tr>
        <RowIssues issues={issues} id={id} columns={columns.length + 1} />
      </>
    );
  },
  (before, after) =>
    before.field === after.field &&
    before.index === after.index &&
    before.last === after.last &&
    before.selected === after.selected &&
    before.types === after.types &&
    JSON.stringify(before.issues) === JSON.stringify(after.issues),
);
