import type { Draft, Reserved } from '../api/types';
import { findUsages, fullName, type Path } from '../model/draft';
import { t } from '../texts';

/** The title of a module, message or enum. */
export function ElementTitle({ name, onDelete }: { name: string; onDelete: () => void }) {
  return (
    <div className="title-row">
      <h1>{name}</h1>
      <button type="button" className="danger" onClick={onDelete}>
        {t('action.delete')}
      </button>
    </div>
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

/** Lists the fields that use a type, with links to their messages. */
export function Usages({ draft, path, onSelect }: { draft: Draft; path: Path; onSelect: (path: Path) => void }) {
  const usages = findUsages(draft, fullName(draft, path));
  return (
    <section className="usages">
      <h3>{t('type.usages')}</h3>
      {usages.length === 0 ? (
        <p className="hint">{t('type.no_usages')}</p>
      ) : (
        <ul>
          {usages.map((usage) => (
            <li key={usage.label}>
              <button type="button" className="link" onClick={() => onSelect(usage.path)}>
                {usage.label}
              </button>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
