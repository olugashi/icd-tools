import { memo, useId, useState } from 'react';
import type { Cardinality, Field, Issue, Message } from '../api/types';
import { moveItem, newField, type Path, updateAt } from '../model/draft';
import { type Column, columns, mapKeyTypes, parseCells, parseNumber, setCell, type TypeNames } from '../model/fieldTypes';
import { issueText, t } from '../texts';
import { FormField, TextInput } from './common';
import type { Edit } from './Editor';
import { Outdated } from './MessageEditor';
import { TypeInput } from './TypeInput';
import { useGrid } from './useGrid';

interface FieldTableProps {
  message: Message;
  path: Path;
  edit: Edit;
  types: TypeNames;
  /** The name of the module that contains the message. */
  module: string;
  issues: Issue[];
}

export function FieldTable({ message, path, edit, types, module, issues }: FieldTableProps) {
  const { fields } = message;
  const [selected, setSelected] = useState(0);
  const setFields = (change: (fields: Field[]) => Field[]) => edit((draft) => updateAt(draft, `${path}/fields`, change));
  const setField = (index: number, change: (field: Field) => Field) =>
    setFields((list) => list.map((field, i) => (i === index ? change(field) : field)));
  const remove = (index: number) => setFields((list) => list.filter((_, i) => i !== index));
  const append = () => setFields((list) => [...list, newField()]);
  const move = (from: number, to: number) => setFields((list) => moveItem(list, from, to));
  const grid = useGrid({ rows: fields.length, onMove: move, onDelete: remove, onAppend: append });

  const paste = (text: string, row: number, column: Column) => {
    const cells = parseCells(text);
    const first = columns.indexOf(column);
    setFields((list) => {
      const result = [...list];
      cells.forEach((values, offset) => {
        const start = result[row + offset] ?? newField();
        result[row + offset] = values.reduce((field, value, index) => {
          const target = columns[first + index];
          return target ? setCell(field, target, value, types) : field;
        }, start);
      });
      return result;
    });
  };

  const byRow = new Map<number, Issue[]>();
  for (const issue of issues) {
    const match = issue.location.startsWith(`${path}/fields/`) ? /^\d+/.exec(issue.location.slice(path.length + 8)) : null;
    if (match) {
      byRow.set(Number(match[0]), [...(byRow.get(Number(match[0])) ?? []), issue]);
    }
  }
  const current = fields[Math.min(selected, fields.length - 1)];
  const currentIndex = Math.min(selected, fields.length - 1);

  return (
    <section aria-label={t('field.table')}>
      <h2>{t('field.table')}</h2>
      {fields.length === 0 && <p className="hint">{t('field.none')}</p>}
      <div
        className="table-scroll"
        onPaste={(event) => {
          const text = event.clipboardData.getData('text/plain');
          const cell = (event.target as HTMLElement).dataset;
          if (cell.column && /[\t\n]/.test(text.trimEnd())) {
            event.preventDefault();
            paste(text, Number(cell.row), cell.column as Column);
          } else if (fields.length === 0) {
            event.preventDefault();
            paste(text, 0, 'name');
          }
        }}
      >
        {fields.length === 0 ? (
          <input
            className="paste-target" readOnly value="" aria-label={t('field.none')}
            placeholder="Ctrl+V"
          />
        ) : (
          <table
            className="grid" ref={grid.ref} onKeyDown={grid.onKeyDown}
            onFocus={(event) => {
              const row = (event.target as HTMLElement).dataset.row;
              if (row !== undefined) {
                setSelected(Number(row));
              }
            }}
          >
            <thead>
              <tr>
                <th className="number">{t('field.number')}</th>
                {columns.map((column) => (
                  <th key={column} className={column}>
                    {t(`field.${column}`)}
                  </th>
                ))}
                <th className="actions">{t('field.actions')}</th>
              </tr>
            </thead>
            <tbody>
              {fields.map((field, index) => (
                <Row
                  key={index} field={field} index={index} last={index === fields.length - 1} selected={index === currentIndex}
                  types={types} module={module} issues={byRow.get(index) ?? none}
                  onCell={(column, text) => setField(index, (item) => setCell(item, column, text, types))}
                  onMove={(to) => move(index, to)} onDelete={() => remove(index)}
                />
              ))}
            </tbody>
          </table>
        )}
      </div>
      <button
        type="button"
        onClick={() => {
          append();
          grid.focus(fields.length, 'name');
        }}
      >
        {t('field.add')}
      </button>
      {current && (
        <section className="details" key={currentIndex}>
          <h3>{t('field.details', current.name || `#${current.number ?? ''}`)}</h3>
          <FormField
            multiline label={t('field.comment')} value={current.comment}
            onCommit={(comment) => setField(currentIndex, (field) => ({ ...field, comment }))}
          />
          <p>
            <span className="label">{t('field.full_type')}</span> <code>{current.type}</code>
          </p>
          {current.cardinality === 'single' && (
            <FormField
              label={t('field.group')} hint={t('field.group_hint')} value={current.group ?? ''}
              issues={(byRow.get(currentIndex) ?? none).filter((issue) => issue.location.endsWith('/group'))}
              onCommit={(group) => setField(currentIndex, (field) => ({ ...field, group: group.trim() || null }))}
            />
          )}
          {current.cardinality === 'map' && (
            <label>
              {t('field.key_type')}
              <select
                value={current.keyType ?? 'string'}
                onChange={(event) => setField(currentIndex, (field) => ({ ...field, keyType: event.target.value }))}
              >
                {mapKeyTypes.map((type) => (
                  <option key={type}>{type}</option>
                ))}
              </select>
            </label>
          )}
          <Outdated value={current.deprecated} onChange={(deprecated) => setField(currentIndex, (field) => ({ ...field, deprecated }))} />
        </section>
      )}
    </section>
  );
}

const none: Issue[] = [];

interface RowProps {
  field: Field;
  index: number;
  last: boolean;
  selected: boolean;
  types: TypeNames;
  module: string;
  issues: Issue[];
  onCell: (column: Column, text: string) => void;
  onMove: (to: number) => void;
  onDelete: () => void;
}

/** The callbacks are ignored, because they always act on the latest draft. */
const Row = memo(
  function Row({ field, index, last, selected, types, module, issues, onCell, onMove, onDelete }: RowProps) {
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
            const invalid = issues.some((issue) => issue.location.endsWith(`/${column}`));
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
          <td className="actions">
            <button type="button" tabIndex={-1} disabled={index === 0} aria-label={t('field.move_up', index + 1)} onClick={() => onMove(index - 1)}>
              ↑
            </button>
            <button type="button" tabIndex={-1} disabled={last} aria-label={t('field.move_down', index + 1)} onClick={() => onMove(index + 1)}>
              ↓
            </button>
            <button type="button" tabIndex={-1} aria-label={t('field.delete', index + 1)} onClick={onDelete}>
              ×
            </button>
          </td>
        </tr>
        {issues.length > 0 && (
          <tr className="row-issues">
            <td />
            <td colSpan={columns.length + 1} id={id}>
              {issues.map((issue, i) => (
                <p key={i} className="problem">
                  {issueText(issue)}
                </p>
              ))}
            </td>
          </tr>
        )}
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
