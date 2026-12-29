import type { Cardinality, Draft, Field } from '../api/types';
import { allTypes } from './draft';

/** Scalar types in the order of the suggestions. */
export const scalarTypes = [
  'double', 'float', 'int32', 'uint32', 'int64', 'uint64', 'bool', 'string', 'bytes',
  'sint32', 'sint64', 'fixed32', 'fixed64', 'sfixed32', 'sfixed64',
] as const;

export const mapKeyTypes = scalarTypes.filter((type) => !['double', 'float', 'bytes'].includes(type));

const wellKnownTypes = ['google.protobuf.Timestamp', 'google.protobuf.Duration'];

/** Words that people use for a type. */
const aliases: Record<string, string> = {
  text: 'string', str: 'string', decimal: 'double', real: 'double', number: 'double',
  integer: 'int32', int: 'int32', short: 'int32', long: 'int64', byte: 'uint32', ushort: 'uint32', uint: 'uint32',
  int16: 'int32', int8: 'int32', uint16: 'uint32', uint8: 'uint32', ulong: 'uint64',
  boolean: 'bool', 'yes/no': 'bool', float32: 'float', float64: 'double', binary: 'bytes',
  datetime: 'google.protobuf.Timestamp', time: 'google.protobuf.Timestamp',
};

export interface TypeNames {
  /** The text to show for a full type name. */
  label: (type: string) => string;
  /** The full type name for a text. An unknown text is returned unchanged, and the server reports it. */
  resolve: (text: string) => string;
  /** All types that a field can have: the standard types first, then the types of each module. */
  options: TypeOption[];
}

export interface TypeOption {
  /** The full name. */
  type: string;
  /** The name without the package. */
  name: string;
  /** The name of the module, or an empty text for a standard type. */
  source: string;
  kind: 'standard' | 'message' | 'enum';
}

/** Finds the types that contain every word of the search, in their name, module or package. */
export function filterTypes(options: TypeOption[], search: string, source: string | null): TypeOption[] {
  const words = search.toLowerCase().split(/\s+/).filter(Boolean);
  const alias = aliases[search.trim().toLowerCase()];
  return options.filter(
    (option) =>
      (source === null || option.source === source) &&
      (option.type === alias || words.every((word) => `${option.source} ${option.type}`.toLowerCase().includes(word))),
  );
}

/** Shows types by their last name, unless two types share it. */
export function createTypeNames(draft: Draft): TypeNames {
  const types = allTypes(draft);
  const full = [...types.map((type) => type.name), ...wellKnownTypes];
  const short = (name: string) => name.slice(name.lastIndexOf('.') + 1);
  const count = new Map<string, number>();
  for (const name of [...full, ...scalarTypes]) {
    const key = short(name).toLowerCase();
    count.set(key, (count.get(key) ?? 0) + 1);
  }

  const label = (type: string) =>
    full.includes(type) && count.get(short(type).toLowerCase()) === 1 ? short(type) : type;
  const byText = new Map<string, string>();
  for (const [alias, type] of Object.entries(aliases)) {
    byText.set(alias, type);
  }
  for (const name of full) {
    byText.set(name.toLowerCase(), name);
    byText.set(label(name).toLowerCase(), name);
  }
  for (const type of scalarTypes) {
    byText.set(type, type);
  }

  return {
    label,
    resolve: (text) => {
      const trimmed = text.trim();
      // Two names can differ only in upper and lower case.
      return full.includes(trimmed) ? trimmed : (byText.get(trimmed.toLowerCase()) ?? trimmed);
    },
    options: [
      ...[...scalarTypes, ...wellKnownTypes].map((type) => ({ type, name: short(type), source: '', kind: 'standard' as const })),
      ...draft.modules.flatMap((module) =>
        types
          .filter((type) => type.module === module)
          .map((type) => ({ type: type.name, name: type.name.slice(module.package.length + 1), source: module.name, kind: type.kind })),
      ),
    ],
  };
}

const cardinalities: Record<string, Cardinality> = {
  '': 'single', single: 'single', one: 'single', '1': 'single', required: 'single',
  optional: 'optional', '0..1': 'optional',
  list: 'list', repeated: 'list', array: 'list', many: 'list', '*': 'list',
  map: 'map',
};

/** The columns that can be pasted, in the order of the table. */
export const columns = ['name', 'type', 'cardinality', 'unit', 'min', 'max', 'comment'] as const;
export type Column = (typeof columns)[number];

/** Reads a number. Returns undefined if the text is not a number. */
export function parseNumber(text: string): number | null | undefined {
  const trimmed = text.trim();
  if (trimmed === '') {
    return null;
  }
  const value = Number(trimmed.replace('\u2212', '-'));
  return Number.isFinite(value) ? value : undefined;
}

/** Applies the text of a cell to a field. A text that does not fit the column is ignored. */
export function setCell(field: Field, column: Column, text: string, types: TypeNames): Field {
  switch (column) {
    case 'name':
      return { ...field, name: text.trim() };
    case 'type':
      return { ...field, type: types.resolve(text) };
    case 'cardinality': {
      const cardinality = cardinalities[text.trim().toLowerCase()];
      return cardinality ? { ...field, cardinality } : field;
    }
    case 'unit':
      return { ...field, unit: text.trim() };
    case 'min':
    case 'max': {
      const value = parseNumber(text);
      return value === undefined ? field : { ...field, [column]: value };
    }
    case 'comment':
      return { ...field, comment: text };
  }
}

/** Splits text copied from a spreadsheet. A cell in quotes can contain tabs and line breaks. */
export function parseCells(text: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let position = 0;
  const source = text.replace(/\r\n?/g, '\n').replace(/\n$/, '');
  for (;;) {
    let cell = '';
    const quoted = source[position] === '"' ? /^"((?:[^"]|"")*)"(?=[\t\n]|$)/.exec(source.slice(position)) : null;
    if (quoted) {
      cell = quoted[1]!.replaceAll('""', '"');
      position += quoted[0].length;
    } else {
      while (position < source.length && source[position] !== '\t' && source[position] !== '\n') {
        cell += source[position++];
      }
    }
    row.push(cell);
    const separator = source[position++];
    if (separator !== '\t') {
      rows.push(row);
      row = [];
      if (separator === undefined) {
        return rows;
      }
    }
  }
}
