import { describe, expect, it } from 'vitest';
import type { Draft, Enum } from '../api/types';
import {
  allTypes, findUsages, getAt, moveItem, newEnum, newField, newMessage, newModule, removeAt, rename, renameEnum, updateAt,
} from './draft';
import { createTypeNames, filterTypes, parseCells, parseNumber, setCell } from './fieldTypes';

const draft: Draft = {
  name: 'Example',
  modules: [
    { ...newModule('common'), messages: [{ ...newMessage('Point'), enums: [newEnum('Kind')] }] },
    {
      ...newModule('nav'),
      messages: [
        {
          ...newMessage('Report'),
          fields: [
            newField({ name: 'point', type: 'common.v1.Point' }),
            newField({ name: 'kind', type: 'common.v1.Point.Kind' }),
          ],
        },
      ],
    },
  ],
};
const typesOf = (value: Draft) => value.modules[1]!.messages[0]!.fields.map((field) => field.type);

describe('draft', () => {
  it('lists nested types with their full names', () => {
    expect(allTypes(draft).map((type) => type.name)).toEqual(['common.v1.Point', 'common.v1.Point.Kind', 'nav.v1.Report']);
  });

  it('renames a type together with every reference to it and to its nested types', () => {
    expect(typesOf(rename(draft, 'modules/0/messages/0', 'name', 'Position'))).toEqual([
      'common.v1.Position',
      'common.v1.Position.Kind',
    ]);
  });

  it('renames a package together with every reference', () => {
    expect(typesOf(rename(draft, 'modules/0', 'package', 'shared.v1'))[0]).toBe('shared.v1.Point');
  });

  it('does not move references to another type that already has the new name', () => {
    const two = { ...draft, modules: [{ ...draft.modules[0]!, messages: [...draft.modules[0]!.messages, newMessage('Other')] }, draft.modules[1]!] };
    expect(typesOf(rename(two, 'modules/0/messages/0', 'name', 'Other'))[0]).toBe('common.v1.Point');
  });

  it('renames the generated zero value of an enum that is not published', () => {
    const zero = { name: 'KIND_UNSPECIFIED', number: 0, comment: '', deprecated: false };
    const path = 'modules/0/messages/0/enums/0';
    const withZero = updateAt(draft, `${path}/values`, () => [zero]);
    const nameAfter = (canRename: boolean) =>
      getAt<Enum>(renameEnum(withZero, path, 'GPSMode', canRename), path)!.values[0]!.name;

    expect(nameAfter(true)).toBe('GPS_MODE_UNSPECIFIED');
    expect(nameAfter(false)).toBe('KIND_UNSPECIFIED');
  });

  it('finds the fields that use a type', () => {
    expect(findUsages(draft, 'common.v1.Point').map((usage) => usage.label)).toEqual(['nav.v1.Report.point', 'nav.v1.Report.kind']);
  });

  it('removes and moves items', () => {
    expect(removeAt(draft, 'modules/0').modules.map((module) => module.name)).toEqual(['nav']);
    expect(moveItem(['a', 'b', 'c'], 0, 2)).toEqual(['b', 'c', 'a']);
    expect(moveItem(['a', 'b'], 0, 2)).toEqual(['a', 'b']);
  });
});

describe('field types', () => {
  const types = createTypeNames(draft, 'nav');

  it('understands names, common words and different case', () => {
    expect(['Point', 'point', 'text', 'Integer', 'int32', 'common.v1.Point.Kind'].map(types.resolve)).toEqual([
      'common.v1.Point', 'common.v1.Point', 'string', 'int32', 'int32', 'common.v1.Point.Kind',
    ]);
    expect(types.resolve('Missing')).toBe('Missing');
  });

  it('shows the full name of a type from another module, and also reads the short form', () => {
    expect(['common.v1.Point', 'common.v1.Point.Kind', 'nav.v1.Report', 'double'].map(types.label)).toEqual([
      'common.v1.Point', 'common.v1.Point.Kind', 'Report', 'double',
    ]);
    expect(['common::Point', 'COMMON::point.kind', 'nav::Report'].map(types.resolve)).toEqual([
      'common.v1.Point', 'common.v1.Point.Kind', 'nav.v1.Report',
    ]);
    expect(filterTypes(types.options, 'common::poi', null).map((option) => option.type)).toContain('common.v1.Point');
  });

  it('never guesses between two modules, and prefers the module that is being edited', () => {
    const two = { ...draft, modules: [...draft.modules, { ...newModule('other'), messages: [newMessage('Point')] }] };
    expect(createTypeNames(two, 'nav').resolve('Point')).toBe('Point');
    expect(createTypeNames(two, 'nav').resolve('other::Point')).toBe('other.v1.Point');
    expect(createTypeNames(two, 'other').resolve('Point')).toBe('other.v1.Point');
  });

  it('reads every name that it shows as the same type', () => {
    const odd = { ...draft, modules: [...draft.modules, { ...newModule('odd'), messages: ['Timestamp', 'string', 'Point', 'point'].map((name) => newMessage(name)) }] };
    for (const module of ['common', 'nav', 'odd']) {
      const names = createTypeNames(odd, module);
      for (const { type } of names.options) {
        expect(names.resolve(names.label(type))).toBe(type);
      }
    }
  });

  it('offers standard types and the types of every module, and searches both', () => {
    const names = (search: string, source: string | null = null) =>
      filterTypes(types.options, search, source).map((option) => `${option.source}:${option.name}`);

    expect(names('', 'common')).toEqual(['common:Point', 'common:Point.Kind']);
    expect(names('common kind')).toEqual(['common:Point.Kind']);
    expect(names('text')).toEqual([':string']);
    expect(names('point', '')).toEqual([]);
    expect(names('', '')).toContain(':Timestamp');
  });

  it('reads numbers and rejects other text', () => {
    expect(['', ' 2.5 ', '-1e3', '\u22125', 'abc'].map(parseNumber)).toEqual([null, 2.5, -1000, -5, undefined]);
  });

  it('keeps a value when the text does not fit the column', () => {
    expect(setCell(newField({ min: 1 }), 'min', 'abc', types).min).toBe(1);
    expect(setCell(newField(), 'cardinality', 'Repeated', types).cardinality).toBe('list');
  });

  it('splits spreadsheet text with quotes and line breaks', () => {
    expect(parseCells('a\tb\r\n"x ""y""\nz"\t2\r\n')).toEqual([['a', 'b'], ['x "y"\nz', '2']]);
    expect(parseCells('a\t\n\tb')).toEqual([['a', ''], ['', 'b']]);
  });
});
