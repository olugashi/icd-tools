import { useState } from 'react';
import type { Field, Issue, Message } from '../api/types';
import { type Edit, moveItem, newField, type Path, updateAt } from '../model/draft';
import { type Column, columns, parseCells, pasteCells, setCell, type TypeNames } from '../model/fieldTypes';
import { issuesByRow } from '../model/issues';
import { t } from '../texts';
import { FieldDetails } from './FieldDetails';
import { FieldRow } from './FieldRow';
import { useGrid } from './useGrid';

interface FieldTableProps {
  message: Message;
  path: Path;
  edit: Edit;
  types: TypeNames;
  /** The name of the module that contains the message. */
  module: string;
  issues: Issue[];
  /** The field that is selected first. */
  initialRow?: number;
  onRow?: (row: number) => void;
  /** Shows what is inside the type of a field. */
  onInspect?: (row: number, focus: boolean) => void;
}

export function FieldTable({ message, path, edit, types, module, issues, initialRow = 0, onRow, onInspect }: FieldTableProps) {
  const { fields } = message;
  const [selected, setSelected] = useState(initialRow);
  const select = (row: number) => {
    setSelected(row);
    onRow?.(row);
  };
  const setFields = (change: (fields: Field[]) => Field[]) => edit((draft) => updateAt(draft, `${path}/fields`, change));
  const setField = (index: number, change: (field: Field) => Field) =>
    setFields((list) => list.map((field, i) => (i === index ? change(field) : field)));
  const remove = (index: number) => setFields((list) => list.filter((_, i) => i !== index));
  const append = () => setFields((list) => [...list, newField()]);
  const move = (from: number, to: number) => setFields((list) => moveItem(list, from, to));
  const grid = useGrid({ rows: fields.length, onMove: move, onDelete: remove, onAppend: append });

  const paste = (text: string, row: number, column: Column) =>
    setFields((list) => pasteCells(list, parseCells(text), row, column, types));

  const byRow = issuesByRow(issues, `${path}/fields`);
  const currentIndex = Math.min(selected, fields.length - 1);
  const current = fields[currentIndex];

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
                select(Number(row));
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
                <FieldRow
                  key={index} field={field} index={index} last={index === fields.length - 1} selected={index === currentIndex}
                  types={types} module={module} issues={byRow.get(index) ?? none}
                  onCell={(column, text) => setField(index, (item) => setCell(item, column, text, types))}
                  onInspect={(row, focus) => {
                    select(row);
                    onInspect?.(row, focus);
                  }}
                  onMove={move} onDelete={remove}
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
        <FieldDetails
          key={currentIndex} field={current} issues={byRow.get(currentIndex) ?? none}
          onChange={(values) => setField(currentIndex, (field) => ({ ...field, ...values }))}
        />
      )}
    </section>
  );
}

const none: Issue[] = [];
