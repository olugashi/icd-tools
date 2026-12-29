import { useId } from 'react';
import type { Draft, Enum, EnumValue, Issue, Module } from '../api/types';
import { allTypes, fullName, getAt, moveItem, type Path, renameEnum, updateAt } from '../model/draft';
import { issueText, t } from '../texts';
import { FormField, TextInput } from './common';
import { type Edit, issuesOf, Usages } from './Editor';
import { Outdated, Retired } from './MessageEditor';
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

  const old: Draft = { name: '', modules: published ?? [] };
  const before = allTypes(old).find((type) => type.kind === 'enum' && type.name === fullName(draft, path));
  const locked = new Set(before ? getAt<Enum>(old, before.path)?.values.map((value) => value.number) : []);

  return (
    <article>
      <div className="title-row">
        <h1>{item.name}</h1>
        <button type="button" className="danger" onClick={onDelete}>
          {t('action.delete')}
        </button>
      </div>
      <FormField
        label={t('type.name')} value={item.name} issues={issuesOf(issues, path, 'name')}
        onCommit={(name) => edit((current) => renameEnum(current, path, name.trim(), !locked.has(0)))}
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
              const rowIssues = issues.filter((issue) => issue.location.startsWith(`${path}/values/${index}/`));
              const invalid = (column: string) => rowIssues.some((issue) => issue.location.endsWith(`/${column}`));
              const cell = (column: string) => ({ 'data-row': index, 'data-column': column });
              const isLocked = value.number !== null && locked.has(value.number);
              return [
                <tr key={index}>
                  <td className="number">
                    {isLocked ? (
                      <span title={t('enum.number_locked')}>{value.number}</span>
                    ) : (
                      <TextInput
                        value={value.number?.toString() ?? ''} label={t('field.cell', t('field.number'), index + 1)}
                        invalid={invalid('number')} describedBy={rowIssues.length > 0 ? `${id}-${index}` : undefined} data={cell('number')}
                        check={(text) => (/^-?\d{1,9}$/.test(text.trim()) ? null : t('field.not_number'))}
                        onCommit={(text) => setValue(index, { number: Number(text) })}
                      />
                    )}
                  </td>
                  <td className="name">
                    <TextInput
                      value={value.name} label={t('field.cell', t('field.name'), index + 1)} invalid={invalid('name')}
                      describedBy={rowIssues.length > 0 ? `${id}-${index}` : undefined} data={cell('name')}
                      onCommit={(name) => setValue(index, { name: name.trim() })}
                    />
                  </td>
                  <td className="comment">
                    <TextInput
                      value={value.comment.replaceAll('\n', ' ')} label={t('field.cell', t('field.comment'), index + 1)}
                      data={cell('comment')} onCommit={(comment) => setValue(index, { comment })}
                    />
                  </td>
                  <td className="actions">
                    <button type="button" tabIndex={-1} disabled={index === 0} aria-label={t('field.move_up', index + 1)} onClick={() => move(index, index - 1)}>
                      ↑
                    </button>
                    <button type="button" tabIndex={-1} disabled={index === item.values.length - 1} aria-label={t('field.move_down', index + 1)} onClick={() => move(index, index + 1)}>
                      ↓
                    </button>
                    <button type="button" tabIndex={-1} aria-label={t('field.delete', index + 1)} onClick={() => remove(index)}>
                      ×
                    </button>
                  </td>
                </tr>,
                rowIssues.length > 0 && (
                  <tr key={`${index}-issues`} className="row-issues">
                    <td />
                    <td colSpan={3} id={`${id}-${index}`}>
                      {rowIssues.map((issue, i) => (
                        <p key={i} className="problem">
                          {issueText(issue)}
                        </p>
                      ))}
                    </td>
                  </tr>
                ),
              ];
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
