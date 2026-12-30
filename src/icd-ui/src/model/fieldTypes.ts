import type { Cardinality, Draft, Field } from '../api/types';
import { allTypes, newField } from './draft';

/** Scalar types in the order of the suggestions. */
export const scalarTypes = [
  'double', 'float', 'int32', 'uint32', 'int64', 'uint64', 'bool', 'string', 'bytes',
  'sint32', 'sint64', 'fixed32', 'fixed64', 'sfixed32', 'sfixed64',
] as const;

export const mapKeyTypes = scalarTypes.filter((type) => !['double', 'float', 'bytes'].includes(type));

const wellKnownTypes = ['google.protobuf.Timestamp', 'google.protobuf.Duration'];

/** A type that has nothing inside. */
export const isStandardType = (type: string) => [...scalarTypes, ...wellKnownTypes].includes(type);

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
  kind: 'standard' | 'message' | 'structure' | 'enum';
}

/** Finds the types that contain every word of the search, in their name, module or package. */
export function filterTypes(options: TypeOption[], search: string, source: string | null): TypeOption[] {
  const words = search.toLowerCase().split(/\s+|::/).filter(Boolean);
  const alias = aliases[search.trim().toLowerCase()];
  return options.filter(
    (option) =>
      (source === null || option.source === source) &&
      (option.type === alias || words.every((word) => `${option.source} ${option.type}`.toLowerCase().includes(word))),
  );
}

/** Finds the first type for each text. A text that means more than one type is left out. */
function uniqueTexts(entries: [text: string, type: string][]): Map<string, string> {
  const result = new Map<string, string>();
  const ambiguous = new Set<string>();
  for (const [text, type] of entries) {
    if ((result.get(text) ?? type) !== type) {
      ambiguous.add(text);
    }
    result.set(text, type);
  }
  ambiguous.forEach((text) => result.delete(text));
  return result;
}

/**
 * Creates the names that the user sees while editing a module. A type of that module has its own name, such as
 * `Position`. A type of another module has its full name, such as `common.v1.Position`,
 * exactly as in the file. The text `common::Position` is also understood.
 */
export function createTypeNames(draft: Draft, module: string): TypeNames {
  const types = allTypes(draft).map((type) => ({
    full: type.name,
    name: type.name.slice(type.module.package.length + 1),
    source: type.module.name,
  }));
  const standard = [...scalarTypes, ...wellKnownTypes];
  const short = (name: string) => name.slice(name.lastIndexOf('.') + 1);
  const standardNames = new Set(standard.map(short));

  const labels = new Map<string, string>(standard.map((type) => [type, short(type)]));
  for (const { full, name, source } of types) {
    labels.set(full, source === module && !standardNames.has(name) ? name : full);
  }
  const label = (type: string) => labels.get(type) ?? type;

  // The first list that knows a text decides. Text in another case, or without the module, comes last.
  const own = types.filter((type) => type.source === module);
  const exact = [...labels].flatMap(([type, text]): [string, string][] => [[type, type], [text, type]]);
  const known = [
    uniqueTexts(exact),
    uniqueTexts([
      ...exact.map(([text, type]): [string, string] => [text.toLowerCase(), type]),
      ...types.map(({ full, name, source }): [string, string] => [`${source}::${name}`.toLowerCase(), full]),
    ]),
    uniqueTexts(Object.entries(aliases)),
    uniqueTexts(own.map(({ full, name }) => [short(name).toLowerCase(), full])),
    uniqueTexts(types.flatMap(({ full, name }): [string, string][] => [[name.toLowerCase(), full], [short(name).toLowerCase(), full]])),
  ];

  return {
    label,
    resolve: (text) => {
      const trimmed = text.trim();
      return known[0]!.get(trimmed) ?? known.slice(1).map((texts) => texts.get(trimmed.toLowerCase())).find(Boolean) ?? trimmed;
    },
    options: [
      ...standard.map((type) => ({ type, name: short(type), source: '', kind: 'standard' as const })),
      ...allTypes(draft).map((type, index) => ({
        type: type.name, name: types[index]!.name, source: types[index]!.source, kind: type.kind,
      })),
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

/** Writes copied cells over the fields, starting at one cell. Rows that do not exist yet are added. */
export function pasteCells(fields: Field[], cells: string[][], row: number, column: Column, types: TypeNames): Field[] {
  const result = [...fields];
  const first = columns.indexOf(column);
  cells.forEach((values, offset) => {
    result[row + offset] = values.reduce((field, value, index) => {
      const target = columns[first + index];
      return target ? setCell(field, target, value, types) : field;
    }, result[row + offset] ?? newField());
  });
  return result;
}
