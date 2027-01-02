import type { Draft, Issue, Message } from '../api/types';
import { type Edit, getAt, modulePathOf, type Path, rename, updateAt } from '../model/draft';
import { type TypeNames } from '../model/fieldTypes';
import { issuesOf } from '../model/issues';
import { t } from '../texts';
import { FormField } from './common';
import { ElementTitle, Outdated, Retired, Usages } from './elementParts';
import { FieldTable } from './FieldTable';

interface MessageEditorProps {
  message: Message;
  path: Path;
  draft: Draft;
  edit: Edit;
  types: TypeNames;
  issues: Issue[];
  onDelete: () => void;
  onSelect: (path: Path) => void;
  initialRow?: number;
  onRow?: (row: number) => void;
  onInspect?: (row: number, focus: boolean) => void;
}

export function MessageEditor(props: MessageEditorProps) {
  const { message, path, draft, edit, types, issues, onDelete, onSelect } = props;
  const set = (values: Partial<Message>) => edit((current) => updateAt<Message>(current, path, (item) => ({ ...item, ...values })));
  return (
    <article>
      <ElementTitle name={message.name} onDelete={onDelete} />
      <div className="form-grid">
        <FormField
          label={t('type.name')} value={message.name} issues={issuesOf(issues, path, 'name')}
          onCommit={(name) => edit((current) => rename(current, path, 'name', name.trim()))}
        />
        <label className="kind-choice">
          {t('message.kind')}
          <select value={message.sent ? 'message' : 'structure'} onChange={(event) => set({ sent: event.target.value === 'message' })}>
            <option value="message">{t('message.kind.message')}</option>
            <option value="structure">{t('message.kind.structure')}</option>
          </select>
        </label>
      </div>
      <FormField multiline label={t('type.comment')} value={message.comment} onCommit={(comment) => set({ comment })} />
      <Outdated value={message.deprecated} onChange={(deprecated) => set({ deprecated })} />
      <FieldTable
        message={message} path={path} edit={edit} types={types} issues={issues}
        initialRow={props.initialRow} onRow={props.onRow} onInspect={props.onInspect}
        module={getAt<{ name: string }>(draft, modulePathOf(path))?.name ?? ''}
      />
      <Retired reserved={message.reserved} />
      <Usages draft={draft} path={path} onSelect={onSelect} />
    </article>
  );
}
