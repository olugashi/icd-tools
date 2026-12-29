import type { Field, Issue } from '../api/types';
import { mapKeyTypes } from '../model/fieldTypes';
import { t } from '../texts';
import { FormField } from './common';
import { Outdated } from './elementParts';

interface FieldDetailsProps {
  field: Field;
  issues: Issue[];
  onChange: (values: Partial<Field>) => void;
}

/** The properties of the selected field that have no column, and its description with all lines. */
export function FieldDetails({ field, issues, onChange }: FieldDetailsProps) {
  return (
    <section className="details">
      <h3>{t('field.details', field.name || `#${field.number ?? ''}`)}</h3>
      <FormField
        multiline label={t('field.comment')} value={field.comment}
        onCommit={(comment) => onChange({ comment })}
      />
      <p>
        <span className="label">{t('field.full_type')}</span> <code>{field.type}</code>
      </p>
      {field.cardinality === 'single' && (
        <FormField
          label={t('field.group')} hint={t('field.group_hint')} value={field.group ?? ''}
          issues={issues.filter((issue) => issue.location.endsWith('/group'))}
          onCommit={(group) => onChange({ group: group.trim() || null })}
        />
      )}
      {field.cardinality === 'map' && (
        <label>
          {t('field.key_type')}
          <select
            value={field.keyType ?? 'string'}
            onChange={(event) => onChange({ keyType: event.target.value })}
          >
            {mapKeyTypes.map((type) => (
              <option key={type}>{type}</option>
            ))}
          </select>
        </label>
      )}
      <Outdated value={field.deprecated} onChange={(deprecated) => onChange({ deprecated })} />
    </section>
  );
}
