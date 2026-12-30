import { type KeyboardEvent, useEffect, useId, useLayoutEffect, useRef, useState } from 'react';
import { filterTypes, type TypeNames, type TypeOption } from '../model/fieldTypes';
import { t, type TextKey } from '../texts';

interface TypeInputProps {
  /** The full name of the current type. */
  value: string;
  label: string;
  types: TypeNames;
  /** The module that is being edited. Its types are marked in the list. */
  module: string;
  invalid?: boolean;
  describedBy?: string;
  data: Record<`data-${string}`, string | number>;
  onCommit: (text: string) => void;
  /** Shows what is inside the type. With `focus`, the keyboard goes there too. */
  onInspect?: (focus: boolean) => void;
}

/**
 * Chooses a type. The list shows the standard types and the types of each module in separate groups,
 * so the user decides where a type comes from. The text of the cell searches the list.
 */
export function TypeInput({ value, label, types, module, invalid, describedBy, data, onCommit, onInspect }: TypeInputProps) {
  const id = useId();
  const shown = types.label(value);
  const [text, setText] = useState(shown);
  const [previous, setPrevious] = useState(shown);
  const [open, setOpen] = useState(false);
  const [searching, setSearching] = useState(false);
  const [source, setSource] = useState<string | null>(null);
  const [active, setActive] = useState(-1);
  const input = useRef<HTMLInputElement>(null);
  const popup = useRef<HTMLDivElement>(null);
  /** The text that was reported last. It prevents a second report when the focus leaves the cell. */
  const reported = useRef(shown);
  if (shown !== previous) {
    setPrevious(shown);
    setText(shown);
  }
  useEffect(() => {
    reported.current = shown;
  }, [shown]);

  // Before the user types, show all types instead of only the current one.
  const options = open ? filterTypes(types.options, searching ? text : '', source) : [];
  const sources = [...new Set(types.options.map((option) => option.source))];

  // The table scrolls, and would cut off a list inside it. Place the list on the page instead.
  useLayoutEffect(() => {
    if (!open || !input.current || !popup.current) {
      return;
    }
    const place = () => {
      const cell = input.current!.getBoundingClientRect();
      const list = popup.current!;
      const below = window.innerHeight - cell.bottom - 8;
      const above = cell.top - 8;
      const up = below < 260 && above > below;
      list.style.maxHeight = `${Math.min(380, up ? above : below)}px`;
      list.style.left = `${Math.max(8, Math.min(cell.left, window.innerWidth - list.offsetWidth - 8))}px`;
      list.style.top = up ? 'auto' : `${cell.bottom + 2}px`;
      list.style.bottom = up ? `${window.innerHeight - cell.top + 2}px` : 'auto';
    };
    place();
    window.addEventListener('scroll', place, true);
    window.addEventListener('resize', place);
    return () => {
      window.removeEventListener('scroll', place, true);
      window.removeEventListener('resize', place);
    };
  }, [open]);

  useEffect(() => {
    if (open && active >= 0) {
      document.getElementById(`${id}-${active}`)?.scrollIntoView?.({ block: 'nearest' });
    }
  }, [open, active, id]);

  const close = () => {
    setOpen(false);
    setSearching(false);
    setSource(null);
    setActive(-1);
  };
  const show = () => {
    setOpen(true);
    setActive(-1);
  };
  const report = (next: string) => {
    if (next !== reported.current) {
      reported.current = next;
      onCommit(next);
    }
  };
  const pick = (option: TypeOption) => {
    setText(types.label(option.type));
    if (option.type !== value) {
      onCommit(option.type);
    }
    reported.current = types.label(option.type);
    close();
  };

  // A standard type has nothing inside. While the user types, the cell does not show the type of the field.
  const canInspect = onInspect !== undefined && text === shown && types.options.some((option) => option.type === value && option.kind !== 'standard');

  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'F4' && event.shiftKey) {
      event.preventDefault();
      if (canInspect) {
        close();
        onInspect(true);
      }
    } else if (event.key === 'F4') {
      event.preventDefault();
      open ? close() : show();
    } else if (open && (event.key === 'ArrowDown' || event.key === 'ArrowUp') && !event.altKey) {
      event.preventDefault();
      event.stopPropagation();
      const step = event.key === 'ArrowDown' ? 1 : -1;
      setActive((current) => Math.max(0, Math.min(options.length - 1, current + step)));
    } else if (event.key === 'Enter') {
      const option = options[active];
      if (option) {
        // Stay in the cell, so that the user sees what was chosen.
        event.preventDefault();
        event.stopPropagation();
        pick(option);
      }
    } else if (event.key === 'Escape' && (open || text !== shown)) {
      event.stopPropagation();
      setText(shown);
      close();
    }
  };

  const sourceName = (name: string) =>
    name === '' ? t('types.standard') : name === module ? t('types.this_module', name) : name;

  return (
    <div className="type-input">
      <input
        ref={input} type="text" role="combobox" value={text} aria-label={label} aria-expanded={open}
        aria-controls={`${id}-list`} aria-autocomplete="list" aria-invalid={invalid || undefined} aria-describedby={describedBy}
        aria-activedescendant={open && active >= 0 ? `${id}-${active}` : undefined}
        title={value} autoComplete="off" spellCheck={false} {...data} data-uncommitted={text !== shown || undefined}
        onChange={(event) => {
          setText(event.target.value);
          setSearching(true);
          show();
        }}
        onClick={() => !open && show()}
        onMouseDown={(event) => {
          // The second click would select a word.
          if (event.detail === 2 && canInspect) {
            event.preventDefault();
          }
        }}
        onDoubleClick={() => {
          if (canInspect) {
            close();
            onInspect(false);
          }
        }}
        onKeyDown={onKeyDown}
        onBlur={() => {
          report(text);
          close();
        }}
      />
      {canInspect && (
        <button
          type="button" className="inspect" tabIndex={-1} title={t('inspect.show')}
          aria-label={t('inspect.show_row', Number(data['data-row']) + 1)} onClick={() => onInspect(false)}
        >
          ›
        </button>
      )}
      {open && (
        // Keep the focus in the cell while the user clicks in the list.
        <div className="type-popup" ref={popup} onMouseDown={(event) => event.preventDefault()}>
          <div className="type-sources" role="group" aria-label={t('types.source')}>
            {[null, ...sources].map((name) => (
              <button
                key={name ?? '*'} type="button" tabIndex={-1} aria-pressed={source === name}
                onClick={() => {
                  setSource(name);
                  setActive(-1);
                }}
              >
                {name === null ? t('types.all') : sourceName(name)}
              </button>
            ))}
          </div>
          <div id={`${id}-list`} role="listbox" aria-label={label}>
            {options.length === 0 && <p className="hint">{t('types.none')}</p>}
            {options.map((option, index) => (
              <div key={option.type}>
                {option.source !== options[index - 1]?.source && (
                  <p className="type-group" role="presentation">
                    {sourceName(option.source)}
                  </p>
                )}
                <div
                  id={`${id}-${index}`} role="option" aria-selected={index === active}
                  className={option.type === value ? 'type-option current' : 'type-option'}
                  onClick={() => pick(option)}
                >
                  <code>{types.label(option.type)}</code>
                  <span className="hint">{option.kind === 'standard' ? t(`types.${option.type}` as TextKey) : t(`types.kind.${option.kind}`)}</span>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
