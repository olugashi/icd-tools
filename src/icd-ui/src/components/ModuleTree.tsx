import { type DragEvent, type KeyboardEvent, useRef, useState } from 'react';
import type { Draft, Enum, Message, Module } from '../api/types';
import { getAt, modulePathOf, parentPathOf, type NewItem, type Path, type TypeInfo } from '../model/draft';
import { readSetting, saveSetting } from '../settings';
import { t } from '../texts';

const kinds = ['message', 'structure', 'enum'] as const;

interface ModuleTreeProps {
  /** The project whose expanded modules are remembered. */
  project: string;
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
  const [kind, setKind] = useState<TypeInfo['kind'] | null>(null);

  // A module is known by its file, because its name and its position can change.
  const setting = `expanded.${props.project}`;
  const fileOf = (path: Path) => getAt<{ path: string }>(draft, modulePathOf(path))?.path;
  const [expanded, setExpanded] = useState<string[]>(() => readSetting<string[]>(setting, Array.isArray) ?? []);
  const expand = (files: string[]) => {
    setExpanded(files);
    saveSetting(setting, files);
  };
  const toggle = (file: string, open: boolean) =>
    expand([...expanded.filter((item) => item !== file), ...(open ? [file] : [])]);

  // A message matches by its own name, by a field, or by something inside it.
  // With `all`, the name of the module matches the search, so only the kind matters.
  const fits = (itemKind: TypeInfo['kind'], all: boolean, items: { name: string }[]) =>
    (kind === null || kind === itemKind) && (all || items.some(({ name }) => name.toLowerCase().includes(query)));
  const matchesEnum = (item: Enum, all: boolean) => fits('enum', all, [item, ...item.values]);
  const matchesItself = (message: Message, all: boolean) =>
    fits(message.sent ? 'message' : 'structure', all, [message, ...message.fields]);
  const matches = (message: Message, all: boolean): boolean =>
    matchesItself(message, all) ||
    message.messages.some((item) => matches(item, all)) ||
    message.enums.some((item) => matchesEnum(item, all));
  const nameMatches = (module: { name: string }) => module.name.toLowerCase().includes(query);
  const isVisible = (module: Module) => {
    const all = nameMatches(module);
    return (
      (kind === null && all) ||
      module.messages.some((item) => matches(item, all)) ||
      module.enums.some((item) => matchesEnum(item, all))
    );
  };

  // Show an element that was selected somewhere else, such as a new one.
  const [shownSelection, setShownSelection] = useState<Path | null>(null);
  if (selection !== shownSelection) {
    setShownSelection(selection);
    const file = fileOf(selection);
    if (file !== undefined) {
      if (!expanded.includes(file) && (selection.includes('/', 8) || shownSelection === null)) {
        toggle(file, true);
      }
      const parts = selection.split('/');
      const all = nameMatches(getAt<Module>(draft, modulePathOf(selection))!);
      const item = getAt<Message | Enum | Module>(draft, selection);
      const hidden =
        item &&
        ('package' in item
          ? !isVisible(item)
          : parts.at(-2) === 'enums'
            ? !matchesEnum(item as Enum, all)
            : !matches(item as Message, all));
      if (hidden) {
        setSearch('');
        setKind(null);
      }
    }
  }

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

  const node = (path: Path, name: string, kind: 'module' | TypeInfo['kind'], className = '', problem = problems.has(path)) => (
    <button
      type="button"
      className={`node ${kind} ${className}`}
      aria-current={selection === path || undefined}
      title={kind === 'module' ? name : `${name} (${t(`types.kind.${kind}`)})`}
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
      {kind !== 'module' && (
        <span className="kind" aria-hidden="true">
          {{ message: 'M', structure: 'S', enum: 'E' }[kind]}
        </span>
      )}
      <span className="text">{name || '—'}</span>
      {problem && <span className="dot" role="img" aria-label={t('panel.problems')} />}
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
          matches(message, all) && (
            <li key={index}>
              {node(`${path}/messages/${index}`, message.name, message.sent ? 'message' : 'structure', matchesItself(message, all) ? '' : 'around')}
              {adders(`${path}/messages/${index}`)}
              {children(`${path}/messages/${index}`, message.messages, message.enums, all)}
            </li>
          ),
      )}
      {enums.map(
        (item, index) =>
          matchesEnum(item, all) && <li key={index}>{node(`${path}/enums/${index}`, item.name, 'enum')}</li>,
      )}
    </ul>
  );

  const visible = draft.modules.map(isVisible);
  const anyExpanded = draft.modules.some((module) => expanded.includes(module.path));

  return (
    <nav className="tree" aria-label={t('tree.label')} inert={props.inert}>
      <input
        type="search" placeholder={t('tree.search')} aria-label={t('tree.search')} value={search}
        onChange={(event) => setSearch(event.target.value)}
      />
      {draft.modules.length > 0 && (
        <>
          <div className="kinds" role="group" aria-label={t('tree.show')}>
            {[null, ...kinds].map((name) => (
              <button key={name ?? '*'} type="button" aria-pressed={kind === name} onClick={() => setKind(name)}>
                {t(`tree.show.${name ?? 'all'}`)}
              </button>
            ))}
          </div>
          <button
            type="button" className="link" disabled={query !== ''}
            onClick={() => expand(anyExpanded ? [] : draft.modules.map((module) => module.path))}
          >
            {t(anyExpanded ? 'tree.collapse_all' : 'tree.expand_all')}
          </button>
        </>
      )}
      {draft.modules.length === 0 && <p className="hint">{t('tree.empty')}</p>}
      {draft.modules.length > 0 && !visible.includes(true) && (
        <>
          <p className="hint">{t('tree.no_match')}</p>
          <button
            type="button" className="link"
            onClick={() => {
              setSearch('');
              setKind(null);
            }}
          >
            {t('tree.clear')}
          </button>
        </>
      )}
      <ul>
        {draft.modules.map((module, index) => {
          const path = `modules/${index}`;
          // A search looks into every module.
          const open = query !== '' || expanded.includes(module.path);
          const count = module.messages.length + module.enums.length;
          return (
            visible[index] && (
              <li key={index} {...dropOn(index)}>
                <div
                  className="module-row"
                  onKeyDown={(event: KeyboardEvent) => {
                    if (query === '' && (event.key === 'ArrowRight' || event.key === 'ArrowLeft')) {
                      event.preventDefault();
                      toggle(module.path, event.key === 'ArrowRight');
                    }
                  }}
                >
                  <button
                    type="button" className="toggle" aria-expanded={open} disabled={query !== ''}
                    aria-label={t(open ? 'tree.collapse' : 'tree.expand', module.name)}
                    onClick={() => toggle(module.path, !open)}
                  >
                    {open ? '▾' : '▸'}
                  </button>
                  {node(path, module.name, 'module', '', problems.has(path) || (!open && [...problems].some((item) => item.startsWith(`${path}/`))))}
                  {!open && <span className="count">{count}</span>}
                </div>
                {adders(path)}
                {open && children(path, module.messages, module.enums, nameMatches(module))}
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
