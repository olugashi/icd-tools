import { Fragment, useId } from 'react';
import type { Draft, Enum, EnumValue, Issue, Module } from '../api/types';
import { type Edit, fullName, moveItem, newValuePrefix, type Path, publishedNumbers, renameEnum, updateAt } from '../model/draft';
import { concerns, issuesByRow, issuesOf } from '../model/issues';
import { t } from '../texts';
import { FormField, TextInput } from './common';
import { ElementTitle, Outdated, Retired, Usages } from './elementParts';
import { RowActions, RowIssues } from './gridParts';
import { useGrid } from './useGrid';

interface EnumEditorProps {
  item: Enum;
  path: Path;
  draft: Draft;
  published: Module[] | null;
  edit: Edit;
  issues: Issue[];
  onDelete: () => void;
  onSelect: (path: Path) => void;
}

export function EnumEditor({ item, path, draft, published, edit, issues, onDelete, onSelect }: EnumEditorProps) {
  const id = useId();
  const set = (values: Partial<Enum>) => edit((current) => updateAt<Enum>(current, path, (value) => ({ ...value, ...values })));
  const setValues = (change: (values: EnumValue[]) => EnumValue[]) =>
    edit((current) => updateAt(current, `${path}/values`, change));
  const setValue = (index: number, values: Partial<EnumValue>) =>
    setValues((list) => list.map((value, i) => (i === index ? { ...value, ...values } : value)));
  const append = () => setValues((list) => [...list, { name: '', number: null, comment: '', deprecated: false }]);
  const remove = (index: number) => setValues((list) => list.filter((_, i) => i !== index));
  const move = (from: number, to: number) => setValues((list) => moveItem(list, from, to));
  const grid = useGrid({ rows: item.values.length, onMove: move, onDelete: remove, onAppend: append });

  const locked = publishedNumbers(published, fullName(draft, path));
  const prefix = newValuePrefix(item);
  /** Only the start of a name is no name yet. A pasted full name does not get the start twice. */
  const nameOf = (text: string) => {
    const name = text.trim();
    return name === prefix ? '' : prefix && name.startsWith(prefix + prefix) ? name.slice(prefix.length) : name;
  };
  const byRow = issuesByRow(issues, `${path}/values`);

  return (
    <article>
      <ElementTitle name={item.name} onDelete={onDelete} />
      <FormField
        label={t('type.name')} value={item.name} issues={issuesOf(issues, path, 'name')}
        onCommit={(name) => edit((current) => renameEnum(current, path, name.trim(), locked.size === 0))}
      />
      <FormField multiline label={t('type.comment')} value={item.comment} onCommit={(comment) => set({ comment })} />
      <Outdated value={item.deprecated} onChange={(deprecated) => set({ deprecated })} />
      <h2>{t('enum.values')}</h2>
      <div className="table-scroll">
        <table className="grid enum-grid" ref={grid.ref} onKeyDown={grid.onKeyDown}>
          <thead>
            <tr>
              <th className="number">{t('field.number')}</th>
              <th className="name">{t('field.name')}</th>
              <th className="comment">{t('field.comment')}</th>
              <th className="actions">{t('field.actions')}</th>
            </tr>
          </thead>
          <tbody>
            {item.values.map((value, index) => {
              const issuesHere = byRow.get(index) ?? [];
              const describedBy = issuesHere.length > 0 ? `${id}-${index}` : undefined;
              const cell = (column: string) => ({ 'data-row': index, 'data-column': column });
              return (
                <Fragment key={index}>
                  <tr>
                    <td className="number">
                      {value.number !== null && locked.has(value.number) ? (
                        <span title={t('enum.number_locked')}>{value.number}</span>
                      ) : (
                        <TextInput
                          value={value.number?.toString() ?? ''} label={t('field.cell', t('field.number'), index + 1)}
                          invalid={concerns(issuesHere, 'number')} describedBy={describedBy} data={cell('number')}
                          check={(text) => (/^-?\d{1,9}$/.test(text.trim()) ? null : t('field.not_number'))}
                          onCommit={(text) => setValue(index, { number: Number(text) })}
                        />
                      )}
                    </td>
                    <td className="name">
                      <TextInput
                        value={value.name || prefix} label={t('field.cell', t('field.name'), index + 1)}
                        invalid={concerns(issuesHere, 'name')} describedBy={describedBy}
                        data={{ ...cell('name'), 'data-caret': value.name ? 'all' : 'end' }}
                        onCommit={(name) => setValue(index, { name: nameOf(name) })}
                      />
                    </td>
                    <td className="comment">
                      <TextInput
                        value={value.comment.replaceAll('\n', ' ')} label={t('field.cell', t('field.comment'), index + 1)}
                        data={cell('comment')} onCommit={(comment) => setValue(index, { comment })}
                      />
                    </td>
                    <RowActions index={index} last={index === item.values.length - 1} onMove={move} onDelete={remove} />
                  </tr>
                  <RowIssues issues={issuesHere} id={`${id}-${index}`} columns={3} />
                </Fragment>
              );
            })}
          </tbody>
        </table>
      </div>
      <button
        type="button"
        onClick={() => {
          append();
          grid.focus(item.values.length, 'name');
        }}
      >
        {t('enum.add')}
      </button>
      <Retired reserved={item.reserved} />
      <Usages draft={draft} path={path} onSelect={onSelect} />
    </article>
  );
}
