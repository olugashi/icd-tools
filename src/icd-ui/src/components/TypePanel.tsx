import { type KeyboardEvent, useEffect, useMemo, useRef, useState } from 'react';
import type { Draft, Enum, Field, Message } from '../api/types';
import { allTypes, getAt, type Path, type TypeInfo } from '../model/draft';
import { isStandardType } from '../model/fieldTypes';
import { t, type TextKey } from '../texts';

/** Moves the focus to the type cell of a field. */
export const focusTypeCell = (row: number) =>
  document.querySelector<HTMLElement>(`[data-row="${row}"][data-column="type"]`)?.focus();

interface TypePanelProps {
  draft: Draft;
  /** The selected field, if a message with fields is selected. */
  field: Field | undefined;
  /** A higher number moves the focus into the panel. */
  focus: number;
  onOpen: (path: Path) => void;
  /** The user wants to return to the table. */
  onLeave: () => void;
}

/** Shows what is inside the type of the selected field, so that the user does not have to leave the message. */
export function TypePanel({ draft, field, focus, onOpen, onLeave }: TypePanelProps) {
  const types = useMemo(() => new Map(allTypes(draft).map((type) => [type.name, type])), [draft]);
  const panel = useRef<HTMLDivElement>(null);
  const handled = useRef(0);
  useEffect(() => {
    if (focus > handled.current) {
      panel.current?.querySelector('button')?.focus();
    }
    handled.current = focus;
  }, [focus]);

  if (!field) {
    return <p className="hint">{t('inspect.none')}</p>;
  }
  const type = types.get(field.type);
  if (!type) {
    return (
      <p className="hint">
        {isStandardType(field.type) ? t('inspect.basic', shortName(field.type), t(`types.${field.type}` as TextKey)) : t('inspect.unknown')}
      </p>
    );
  }

  const onKeyDown = (event: KeyboardEvent) => {
    const button = event.target as HTMLElement;
    const step = event.key === 'ArrowDown' ? 1 : event.key === 'ArrowUp' ? -1 : 0;
    const open = button.getAttribute('aria-expanded');
    if (event.key === 'Escape') {
      onLeave();
    } else if (step !== 0) {
      const buttons = [...panel.current!.querySelectorAll('button')];
      buttons[buttons.indexOf(button as HTMLButtonElement) + step]?.focus();
    } else if ((event.key === 'ArrowRight' && open === 'false') || (event.key === 'ArrowLeft' && open === 'true')) {
      button.click();
    } else {
      return;
    }
    event.preventDefault();
  };
  const name = shortName(type.name);
  const { comment } = getAt<Message | Enum>(draft, type.path)!;
  return (
    <div ref={panel} className="type-panel" onKeyDown={onKeyDown}>
      <h2>{name}</h2>
      <p className="hint">
        {t(`types.kind.${type.kind}`)} · {type.module.name}
      </p>
      {comment && <p>{comment}</p>}
      <button type="button" onClick={() => onOpen(type.path)}>
        {t('inspect.open', name)}
      </button>
      {/* Another type starts with everything closed. */}
      <Inside key={type.name} draft={draft} types={types} type={type} around={[type.name]} />
    </div>
  );
}

const shortName = (type: string) => type.slice(type.lastIndexOf('.') + 1);

interface InsideProps {
  draft: Draft;
  types: Map<string, TypeInfo>;
  type: TypeInfo;
  /** The types that are open around this one. They cannot open again inside themselves. */
  around: string[];
}

function Inside({ draft, types, type, around }: InsideProps) {
  const [open, setOpen] = useState<Set<number>>(new Set());
  if (type.kind === 'enum') {
    const { values } = getAt<Enum>(draft, type.path)!;
    return values.length === 0 ? (
      <p className="hint">{t('inspect.no_values')}</p>
    ) : (
      <ul>
        {values.map((value, index) => (
          <li key={index} className="part">
            <span className="number">{value.number ?? '…'}</span> <code>{value.name}</code>{' '}
            {value.comment && <span className="hint">{value.comment}</span>}
          </li>
        ))}
      </ul>
    );
  }

  const { fields } = getAt<Message>(draft, type.path)!;
  return fields.length === 0 ? (
    <p className="hint">{t('inspect.no_fields')}</p>
  ) : (
    <ul>
      {fields.map((field, index) => {
        const inner = types.get(field.type);
        const repeated = around.includes(field.type);
        const range = field.min === null && field.max === null ? '' : `${field.min ?? '…'} – ${field.max ?? '…'}`;
        const text = (
          <>
            <span className="number">{field.number ?? '…'}</span> <code>{field.name}</code>{' '}
            <code className="of">{shortName(field.type)}</code>
            {field.cardinality !== 'single' && <span className="hint"> {t(`cardinality.${field.cardinality}`)}</span>}
            {field.unit && <span className="hint"> [{field.unit}]</span>}
            {repeated && <span className="hint"> {t('inspect.repeated')}</span>}
          </>
        );
        const title = [field.type, range, field.comment].filter(Boolean).join('\n');
        return (
          <li key={index}>
            {inner && !repeated ? (
              <button
                type="button" className="part" aria-expanded={open.has(index)} title={title}
                onClick={() => setOpen((current) => new Set(current.has(index) ? [...current].filter((item) => item !== index) : [...current, index]))}
              >
                {text}
              </button>
            ) : (
              <div className="part" title={title}>
                {text}
              </div>
            )}
            {inner && !repeated && open.has(index) && (
              <Inside draft={draft} types={types} type={inner} around={[...around, inner.name]} />
            )}
          </li>
        );
      })}
    </ul>
  );
}
