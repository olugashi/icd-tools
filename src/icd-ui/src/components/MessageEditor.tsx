import { useRef } from 'react';
import type { Draft, Issue, Message, MessageInfo, Reserved } from '../api/types';
import { emptyInfo, getAt, type Path, rename, updateAt } from '../model/draft';
import { parseNumber, type TypeNames } from '../model/fieldTypes';
import { issueText, t } from '../texts';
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
  const info = message.info;
  /** Keeps the details, in case the user chooses the wrong kind and returns. */
  const lastInfo = useRef(info ?? emptyInfo);
  const set = (values: Partial<Message>) => edit((current) => updateAt<Message>(current, path, (item) => ({ ...item, ...values })));
  const setInfo = (values: Partial<MessageInfo>) => set({ info: { ...emptyInfo, ...info, ...values } });
  const setKind = (kind: string) => {
    lastInfo.current = info ?? lastInfo.current;
    set({ info: kind === 'message' ? lastInfo.current : null });
  };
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
        <label className="kind-choice">
          {t('message.kind')}
          <select value={info ? 'message' : 'structure'} onChange={(event) => setKind(event.target.value)}>
            <option value="message">{t('message.kind.message')}</option>
            <option value="structure">{t('message.kind.structure')}</option>
          </select>
        </label>
      </div>
      {info && (
        <div className="form-grid">
          <FormField label={t('message.source')} value={info.source} onCommit={(source) => setInfo({ source: source.trim() })} />
          <FormField label={t('message.target')} value={info.target} onCommit={(target) => setInfo({ target: target.trim() })} />
          <FormField
            label={t('message.rate')} value={info.rateHz?.toString() ?? ''} issues={issuesOf(issues, path, 'info/rateHz')}
            check={(text) => (parseNumber(text) === undefined ? t('field.not_number') : null)}
            onCommit={(text) => setInfo({ rateHz: parseNumber(text) ?? null })}
          />
          <FormField label={t('message.exchange')} value={info.exchange} onCommit={(exchange) => setInfo({ exchange: exchange.trim() })} />
          <FormField label={t('message.routing_key')} value={info.routingKey} onCommit={(key) => setInfo({ routingKey: key.trim() })} />
        </div>
      )}
      {issuesOf(issues, path, 'info').map((issue) => (
        <p key={issue.code} className="hint warning">
          {issueText(issue)}
        </p>
      ))}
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
