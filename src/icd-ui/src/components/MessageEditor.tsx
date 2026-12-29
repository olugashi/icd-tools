import type { Draft, Issue, Message, MessageInfo, Reserved } from '../api/types';
import { getAt, type Path, rename, updateAt } from '../model/draft';
import { parseNumber, type TypeNames } from '../model/fieldTypes';
import { t } from '../texts';
import { FormField } from './common';
import { type Edit, issuesOf, Usages } from './Editor';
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
}

export function MessageEditor({ message, path, draft, edit, types, issues, onDelete, onSelect }: MessageEditorProps) {
  const set = (values: Partial<Message>) => edit((current) => updateAt<Message>(current, path, (item) => ({ ...item, ...values })));
  const setInfo = (values: Partial<MessageInfo>) => set({ info: { ...message.info, ...values } });
  return (
    <article>
      <div className="title-row">
        <h1>{message.name}</h1>
        <button type="button" className="danger" onClick={onDelete}>
          {t('action.delete')}
        </button>
      </div>
      <div className="form-grid">
        <FormField
          label={t('type.name')} value={message.name} issues={issuesOf(issues, path, 'name')}
          onCommit={(name) => edit((current) => rename(current, path, 'name', name.trim()))}
        />
        <FormField label={t('message.source')} value={message.info.source} onCommit={(source) => setInfo({ source: source.trim() })} />
        <FormField label={t('message.target')} value={message.info.target} onCommit={(target) => setInfo({ target: target.trim() })} />
        <FormField
          label={t('message.rate')} value={message.info.rateHz?.toString() ?? ''} issues={issuesOf(issues, path, 'info/rateHz')}
          check={(text) => (parseNumber(text) === undefined ? t('field.not_number') : null)}
          onCommit={(text) => setInfo({ rateHz: parseNumber(text) ?? null })}
        />
        <FormField label={t('message.exchange')} value={message.info.exchange} onCommit={(exchange) => setInfo({ exchange: exchange.trim() })} />
        <FormField label={t('message.routing_key')} value={message.info.routingKey} onCommit={(key) => setInfo({ routingKey: key.trim() })} />
      </div>
      <FormField multiline label={t('type.comment')} value={message.comment} onCommit={(comment) => set({ comment })} />
      <Outdated value={message.deprecated} onChange={(deprecated) => set({ deprecated })} />
      <FieldTable
        message={message} path={path} edit={edit} types={types} issues={issues}
        module={getAt<{ name: string }>(draft, path.split('/').slice(0, 2).join('/'))?.name ?? ''}
      />
      <Retired reserved={message.reserved} />
      <Usages draft={draft} path={path} onSelect={onSelect} />
    </article>
  );
}

export function Outdated({ value, onChange }: { value: boolean; onChange: (value: boolean) => void }) {
  return (
    <label className="check">
      <input type="checkbox" checked={value} onChange={(event) => onChange(event.target.checked)} />
      {t('type.outdated')}
    </label>
  );
}

export function Retired({ reserved }: { reserved: Reserved }) {
  const items = [
    ...reserved.numbers.map(({ from, to }) => (from === to ? `${from}` : `${from}–${to}`)),
    ...reserved.names,
  ];
  return items.length === 0 ? null : (
    <section className="retired">
      <h3>{t('type.retired')}</h3>
      <p>
        {items.map((item) => (
          <code key={item}>{item}</code>
        ))}
      </p>
      <p className="hint">{t('type.retired_hint')}</p>
    </section>
  );
}
