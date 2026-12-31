import { describe, expect, it } from 'vitest';
import type { Draft, Enum } from '../api/types';
import {
  allTypes, elementPathOf, findUsages, getAt, moveItem, moveToModule, newEnum, newField, newMessage, newModule, publishedNumbers, removeAt, rename,
  renameEnum, updateAt,
} from './draft';
import { createTypeNames, filterTypes, parseCells, parseNumber, setCell } from './fieldTypes';
import { issuesByRow, issuesIn } from './issues';

const draft: Draft = {
  name: 'Example',
  modules: [
    { ...newModule('common'), messages: [{ ...newMessage('Point'), enums: [newEnum('Kind')] }] },
    {
      ...newModule('oven'),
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
    expect(allTypes(draft).map((type) => type.name)).toEqual(['common.v1.Point', 'common.v1.Point.Kind', 'oven.v1.Report']);
  });

  it('renames a type together with every reference to it and to its nested types', () => {
    expect(typesOf(rename(draft, 'modules/0/messages/0', 'name', 'Dough'))).toEqual([
      'common.v1.Dough',
      'common.v1.Dough.Kind',
    ]);
  });

  it('renames a package together with every reference', () => {
    expect(typesOf(rename(draft, 'modules/0', 'package', 'shared.v1'))[0]).toBe('shared.v1.Point');
  });

  it('does not move references to another type that already has the new name', () => {
    const two = { ...draft, modules: [{ ...draft.modules[0]!, messages: [...draft.modules[0]!.messages, newMessage('Other')] }, draft.modules[1]!] };
    expect(typesOf(rename(two, 'modules/0/messages/0', 'name', 'Other'))[0]).toBe('common.v1.Point');
  });

  it('moves a type to another module together with every reference', () => {
    const moved = moveToModule(draft, 'modules/0/messages/0', 1)!;

    expect(moved.path).toBe('modules/1/messages/1');
    expect(allTypes(moved.draft).map((type) => type.name)).toEqual(['oven.v1.Report', 'oven.v1.Point', 'oven.v1.Point.Kind']);
    expect(typesOf(moved.draft)).toEqual(['oven.v1.Point', 'oven.v1.Point.Kind']);
    // Moving it back gives the same references again.
    expect(typesOf(moveToModule(moved.draft, moved.path, 0)!.draft)).toEqual(typesOf(draft));
  });

  it('moves a type out of its message, also in the same module', () => {
    const moved = moveToModule(draft, 'modules/0/messages/0/enums/0', 0)!;

    expect(moved.path).toBe('modules/0/enums/0');
    expect(typesOf(moved.draft)).toEqual(['common.v1.Point', 'common.v1.Kind']);
  });

  it('does not move a type to a module that uses its name', () => {
    const used = updateAt(draft, 'modules/1/enums', () => [newEnum('Point')]);

    expect(moveToModule(used, 'modules/0/messages/0', 1)).toBeNull();
  });

  it('renames the generated zero value of an enum that is not published', () => {
    const zero = { name: 'KIND_UNSPECIFIED', number: 0, comment: '', deprecated: false };
    const path = 'modules/0/messages/0/enums/0';
    const withZero = updateAt(draft, `${path}/values`, () => [zero]);
    const nameAfter = (canRename: boolean) =>
      getAt<Enum>(renameEnum(withZero, path, 'LEDMode', canRename), path)!.values[0]!.name;

    expect(nameAfter(true)).toBe('LED_MODE_UNSPECIFIED');
    expect(nameAfter(false)).toBe('KIND_UNSPECIFIED');
  });

  // NormalizerTests.cs has the same names, because the server creates the value that the UI renames.
  it.each([
    ['BakeMode', 'BAKE_MODE_UNSPECIFIED'],
    ['Link', 'LINK_UNSPECIFIED'],
    ['LEDMode', 'LED_MODE_UNSPECIFIED'],
    ['ABc', 'A_BC_UNSPECIFIED'],
    ['Mode2D', 'MODE2_D_UNSPECIFIED'],
    ['Bake_Mode', 'BAKE_MODE_UNSPECIFIED'],
    ['HTTPServerState', 'HTTP_SERVER_STATE_UNSPECIFIED'],
  ])('knows the zero value that the server creates for %s', (name, zero) => {
    const path = 'modules/0/enums/0';
    const start = { ...draft, modules: [{ ...newModule('a'), enums: [{ ...newEnum(name), values: [{ name: zero, number: 0, comment: '', deprecated: false }] }] }] };

    expect(getAt<Enum>(renameEnum(start, path, 'Other', true), path)!.values[0]!.name).toBe('OTHER_UNSPECIFIED');
  });

  it('renames all values of an enum that is not published, except names of another style', () => {
    const value = (name: string, number: number) => ({ name, number, comment: '', deprecated: false });
    const path = 'modules/0/messages/0/enums/0';
    const start = updateAt(draft, `${path}/values`, () => [value('KIND_NONE', 0), value('KIND_FAST', 1), value('OTHER', 2)]);
    const namesAfter = (name: string, canRename: boolean) =>
      getAt<Enum>(renameEnum(start, path, name, canRename), path)!.values.map((item) => item.name);

    expect(namesAfter('UnitType', true)).toEqual(['UNIT_TYPE_NONE', 'UNIT_TYPE_FAST', 'OTHER']);
    expect(namesAfter('UnitType', false)).toEqual(['KIND_NONE', 'KIND_FAST', 'OTHER']);
    expect(namesAfter('', true)).toEqual(['KIND_NONE', 'KIND_FAST', 'OTHER']);
  });

  it('protects the published numbers of an enum, also inside a message', () => {
    const values = [{ name: 'KIND_UNSPECIFIED', number: 0, comment: '', deprecated: false }];
    const published = updateAt(draft, 'modules/0/messages/0/enums/0/values', () => values).modules;

    expect([...publishedNumbers(published, 'common.v1.Point.Kind')]).toEqual([0]);
    expect(publishedNumbers(published, 'common.v1.Other').size).toBe(0);
    expect(publishedNumbers(null, 'common.v1.Point.Kind').size).toBe(0);
  });

  it('finds the fields that use a type', () => {
    expect(findUsages(draft, 'common.v1.Point').map((usage) => usage.label)).toEqual(['oven.v1.Report.point', 'oven.v1.Report.kind']);
  });

  it('removes and moves items', () => {
    expect(removeAt(draft, 'modules/0').modules.map((module) => module.name)).toEqual(['oven']);
    expect(moveItem(['a', 'b', 'c'], 0, 2)).toEqual(['b', 'c', 'a']);
    expect(moveItem(['a', 'b'], 0, 2)).toEqual(['a', 'b']);
  });
});

describe('issues', () => {
  const issue = (location: string) => ({ code: 'x', location, parameters: [] });

  it('finds the element that a location belongs to', () => {
    expect([
      'modules/0/name', 'modules/1/messages/2/fields/3/type', 'modules/1/messages/2/messages/0/info/rateHz',
      'modules/0/messages/1/enums/0/values/4/name', 'modules/0', 'name',
    ].map(elementPathOf)).toEqual([
      'modules/0', 'modules/1/messages/2', 'modules/1/messages/2/messages/0', 'modules/0/messages/1/enums/0', 'modules/0', '',
    ]);
    expect(issuesIn([issue('modules/0/messages/1/name'), issue('modules/0/messages/10/name')], 'modules/0/messages/1')).toHaveLength(1);
  });

  it('groups the issues of a table by row', () => {
    const rows = issuesByRow(
      [issue('m/fields/1/name'), issue('m/fields/10/name'), issue('m/fields/1/type'), issue('m/name')], 'm/fields',
    );

    expect([...rows].map(([row, issues]) => [row, issues.length])).toEqual([[1, 2], [10, 1]]);
  });
});

describe('field types', () => {
  const types = createTypeNames(draft, 'oven');

  it('understands names, common words and different case', () => {
    expect(['Point', 'point', 'text', 'Integer', 'int32', 'common.v1.Point.Kind'].map(types.resolve)).toEqual([
      'common.v1.Point', 'common.v1.Point', 'string', 'int32', 'int32', 'common.v1.Point.Kind',
    ]);
    expect(types.resolve('Missing')).toBe('Missing');
  });

  it('shows the full name of a type from another module, and also reads the short form', () => {
    expect(['common.v1.Point', 'common.v1.Point.Kind', 'oven.v1.Report', 'double'].map(types.label)).toEqual([
      'common.v1.Point', 'common.v1.Point.Kind', 'Report', 'double',
    ]);
    expect(['common::Point', 'COMMON::point.kind', 'oven::Report'].map(types.resolve)).toEqual([
      'common.v1.Point', 'common.v1.Point.Kind', 'oven.v1.Report',
    ]);
    expect(filterTypes(types.options, 'common::poi', null).map((option) => option.type)).toContain('common.v1.Point');
  });

  it('never guesses between two modules, and prefers the module that is being edited', () => {
    const two = { ...draft, modules: [...draft.modules, { ...newModule('other'), messages: [newMessage('Point')] }] };
    expect(createTypeNames(two, 'oven').resolve('Point')).toBe('Point');
    expect(createTypeNames(two, 'oven').resolve('other::Point')).toBe('other.v1.Point');
    expect(createTypeNames(two, 'other').resolve('Point')).toBe('other.v1.Point');
  });

  it('reads every name that it shows as the same type', () => {
    const odd = { ...draft, modules: [...draft.modules, { ...newModule('odd'), messages: ['Timestamp', 'string', 'Point', 'point'].map((name) => newMessage(name)) }] };
    for (const module of ['common', 'oven', 'odd']) {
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
