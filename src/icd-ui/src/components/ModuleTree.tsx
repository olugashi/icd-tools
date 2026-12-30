import { type DragEvent, useRef, useState } from 'react';
import type { Draft, Enum, Message } from '../api/types';
import { parentPathOf, type NewItem, type Path, type TypeInfo } from '../model/draft';
import { t } from '../texts';

interface ModuleTreeProps {
  /** The tree cannot be used now. */
  inert: boolean;
  draft: Draft;
  selection: Path;
  /** Paths of the elements that have an error. */
  problems: Set<Path>;
  unlisted: string[];
  canInclude: boolean;
  onSelect: (path: Path) => void;
  onAdd: (parent: Path, kind: NewItem) => void;
  /** The user dropped a type on a module. */
  onMove: (path: Path, module: number) => void;
  onAddModule: () => void;
  onInclude: (path: string) => void;
  onImport: (files: File[]) => void;
}

export function ModuleTree(props: ModuleTreeProps) {
  const { draft, selection, problems, onSelect, onAdd } = props;
  const [search, setSearch] = useState('');
  const [dragged, setDragged] = useState<Path | null>(null);
  const [over, setOver] = useState<number | null>(null);
  const fileInput = useRef<HTMLInputElement>(null);
  const query = search.trim().toLowerCase();

  // A message matches by its own name, by a field, or by something inside it.
  const matchesEnum = (item: Enum) =>
    [item.name, ...item.values.map((value) => value.name)].some((name) => name.toLowerCase().includes(query));
  const matches = (message: Message): boolean =>
    [message.name, ...message.fields.map((field) => field.name)].some((name) => name.toLowerCase().includes(query)) ||
    message.messages.some(matches) ||
    message.enums.some(matchesEnum);

  const endDrag = () => {
    setDragged(null);
    setOver(null);
  };
  /** Everything inside a module is a place to drop on it. A type that is already directly in it cannot move there. */
  const dropOn = (index: number) => {
    const accepts = dragged !== null && parentPathOf(dragged) !== `modules/${index}`;
    return {
      className: accepts && over === index ? 'drop' : undefined,
      onDragOver: (event: DragEvent) => {
        if (accepts) {
          event.preventDefault();
          setOver(index);
        }
      },
      onDragLeave: (event: DragEvent) => {
        if (!event.currentTarget.contains(event.relatedTarget as Node | null)) {
          setOver(null);
        }
      },
      onDrop: (event: DragEvent) => {
        event.preventDefault();
        if (accepts) {
          props.onMove(dragged, index);
        }
        endDrag();
      },
    };
  };

  const node = (path: Path, name: string, kind: 'module' | TypeInfo['kind']) => (
    <button
      type="button"
      className={`node ${kind}`}
      aria-current={selection === path || undefined}
      title={kind === 'module' ? undefined : t(`types.kind.${kind}`)}
      onClick={() => onSelect(path)}
      draggable={kind !== 'module'}
      onDragStart={(event) => {
        // Accept the text of the open cell before the elements change.
        (document.activeElement as HTMLElement | null)?.blur();
        event.dataTransfer.setData('text/plain', name);
        event.dataTransfer.effectAllowed = 'move';
        setDragged(path);
      }}
      onDragEnd={endDrag}
    >
      <span className="kind" aria-hidden="true">
        {{ module: '▪', message: 'M', structure: 'S', enum: 'E' }[kind]}
      </span>
      {name || '—'}
      {problems.has(path) && <span className="dot" role="img" aria-label={t('panel.problems')} />}
    </button>
  );

  const adders = (path: Path) =>
    selection === path && (
      <div className="adders">
        {/* Something inside a message is a part of it, so it is not sent on its own. */}
        {!path.includes('/messages/') && (
          <button type="button" className="link" onClick={() => onAdd(path, 'messages')}>
            {t('tree.add_message')}
          </button>
        )}
        <button type="button" className="link" onClick={() => onAdd(path, 'structures')}>
          {t('tree.add_structure')}
        </button>
        <button type="button" className="link" onClick={() => onAdd(path, 'enums')}>
          {t('tree.add_enum')}
        </button>
      </div>
    );

  const children = (path: Path, messages: Message[], enums: Enum[], all: boolean) => (
    <ul>
      {messages.map(
        (message, index) =>
          (all || matches(message)) && (
            <li key={index}>
              {node(`${path}/messages/${index}`, message.name, message.info ? 'message' : 'structure')}
              {adders(`${path}/messages/${index}`)}
              {children(`${path}/messages/${index}`, message.messages, message.enums, all)}
            </li>
          ),
      )}
      {enums.map(
        (item, index) =>
          (all || matchesEnum(item)) && <li key={index}>{node(`${path}/enums/${index}`, item.name, 'enum')}</li>,
      )}
    </ul>
  );

  const visible = draft.modules.map(
    (module) =>
      module.name.toLowerCase().includes(query) || module.messages.some(matches) || module.enums.some(matchesEnum),
  );

  return (
    <nav className="tree" aria-label={t('tree.label')} inert={props.inert}>
      <input
        type="search" placeholder={t('tree.search')} aria-label={t('tree.search')} value={search}
        onChange={(event) => setSearch(event.target.value)}
      />
      {draft.modules.length === 0 && <p className="hint">{t('tree.empty')}</p>}
      {draft.modules.length > 0 && !visible.includes(true) && <p className="hint">{t('tree.no_match')}</p>}
      <ul>
        {draft.modules.map((module, index) => {
          const path = `modules/${index}`;
          return (
            visible[index] && (
              <li key={index} {...dropOn(index)}>
                {node(path, module.name, 'module')}
                {adders(path)}
                {children(path, module.messages, module.enums, module.name.toLowerCase().includes(query))}
              </li>
            )
          );
        })}
      </ul>
      <button type="button" className="add-module" onClick={props.onAddModule}>
        {t('tree.add_module')}
      </button>
      <button
        type="button" className="import" disabled={!props.canInclude} title={props.canInclude ? undefined : t('tree.include_unsaved')}
        onClick={() => fileInput.current?.click()}
      >
        {t('tree.import')}
      </button>
      <input
        ref={fileInput} type="file" accept=".proto" multiple hidden aria-label={t('tree.import')}
        onChange={(event) => {
          const files = [...(event.target.files ?? [])];
          // The same file can be chosen again after it was corrected.
          event.target.value = '';
          if (files.length > 0) {
            props.onImport(files);
          }
        }}
      />
      {props.unlisted.length > 0 && (
        <section className="unlisted">
          <h3>{t('tree.unlisted')}</h3>
          {!props.canInclude && <p className="hint">{t('tree.include_unsaved')}</p>}
          <ul>
            {props.unlisted.map((path) => (
              <li key={path}>
                <button type="button" className="link" disabled={!props.canInclude} onClick={() => props.onInclude(path)}>
                  {t('tree.include', path)}
                </button>
              </li>
            ))}
          </ul>
        </section>
      )}
    </nav>
  );
}
