import type { Draft, Enum, Field, Message, MessageInfo, Module } from '../api/types';

/** Changes the draft. The change always gets the latest draft. */
export type Edit = (change: (draft: Draft) => Draft) => void;

/** A location in the draft, such as `modules/0/messages/1`. The server uses the same form for issues. */
export type Path = string;

/** The path of the module that contains a location. */
export const modulePathOf = (path: Path): Path => path.split('/').slice(0, 2).join('/');

/** The path of the module, message or enum that contains a location. Empty for the project itself. */
export const elementPathOf = (location: Path): Path =>
  /^modules\/\d+(\/messages\/\d+)*(\/enums\/\d+)?/.exec(location)?.[0] ?? '';

/** The path of the element around a message or enum. Empty for a module. */
export const parentPathOf = (path: Path): Path => path.split('/').slice(0, -2).join('/');

export function getAt<T>(draft: Draft, path: Path): T | undefined {
  let current: unknown = draft;
  for (const part of path.split('/')) {
    current = (current as Record<string, unknown> | undefined)?.[part];
  }
  return current as T | undefined;
}

/** Returns a copy of the draft with one changed value. Everything else keeps its identity. */
export function updateAt<T>(draft: Draft, path: Path, change: (value: T) => T): Draft {
  const visit = (value: unknown, parts: string[]): unknown => {
    const [first, ...rest] = parts;
    if (first === undefined) {
      return change(value as T);
    }
    if (Array.isArray(value)) {
      return value.map((item, index) => (index === Number(first) ? visit(item, rest) : item));
    }
    const object = value as Record<string, unknown>;
    return { ...object, [first]: visit(object[first], rest) };
  };
  return visit(draft, path.split('/')) as Draft;
}

export function removeAt(draft: Draft, path: Path): Draft {
  const cut = path.lastIndexOf('/');
  const index = Number(path.slice(cut + 1));
  return updateAt<unknown[]>(draft, path.slice(0, cut), (list) => list.filter((_, i) => i !== index));
}

export function moveItem<T>(list: T[], from: number, to: number): T[] {
  if (to < 0 || to >= list.length) {
    return list;
  }
  const result = [...list];
  const [item] = result.splice(from, 1);
  result.splice(to, 0, item as T);
  return result;
}

/** The full name of the type at a path, such as `navigation.v1.PositionReport`. */
export function fullName(draft: Draft, path: Path): string {
  const parts = path.split('/');
  const names = [getAt<Module>(draft, modulePathOf(path))?.package ?? ''];
  for (let end = 4; end <= parts.length; end += 2) {
    names.push(getAt<{ name: string }>(draft, parts.slice(0, end).join('/'))?.name ?? '');
  }
  return names.join('.');
}

export interface TypeInfo {
  name: string;
  path: Path;
  kind: 'message' | 'structure' | 'enum';
  module: Module;
}

/** All messages and enums of the project, including nested ones. */
export function allTypes(draft: Draft): TypeInfo[] {
  const result: TypeInfo[] = [];
  const visit = (scope: string, path: Path, module: Module, messages: Message[], enums: Enum[]) => {
    messages.forEach((message, index) => {
      const name = `${scope}.${message.name}`;
      const here = `${path}/messages/${index}`;
      result.push({ name, path: here, kind: message.info ? 'message' : 'structure', module });
      visit(name, here, module, message.messages, message.enums);
    });
    enums.forEach((item, index) =>
      result.push({ name: `${scope}.${item.name}`, path: `${path}/enums/${index}`, kind: 'enum', module }),
    );
  };
  draft.modules.forEach((module, index) =>
    visit(module.package, `modules/${index}`, module, module.messages, module.enums),
  );
  return result;
}

const isInside = (type: string, name: string) => type === name || type.startsWith(`${name}.`);

/** Changes every reference to a type, a type inside it, or a package. */
export function renameReferences(draft: Draft, from: string, to: string): Draft {
  if (from === to) {
    return draft;
  }
  const visit = (message: Message): Message => ({
    ...message,
    fields: message.fields.map((field) =>
      isInside(field.type, from) ? { ...field, type: to + field.type.slice(from.length) } : field,
    ),
    messages: message.messages.map(visit),
  });
  return { ...draft, modules: draft.modules.map((module) => ({ ...module, messages: module.messages.map(visit) })) };
}

/** Renames a message, an enum or a package, together with every reference to it. */
export function rename(draft: Draft, path: Path, property: 'name' | 'package', value: string): Draft {
  const before = fullName(draft, path);
  const changed = updateAt<Record<string, unknown>>(draft, path, (item) => ({ ...item, [property]: value }));
  // While two types have the same name, the references are ambiguous. Leave them as they are.
  const taken = allTypes(draft).some((type) => type.name === fullName(changed, path));
  return taken ? changed : renameReferences(changed, before, fullName(changed, path));
}

/**
 * Moves a message, a structure or an enum to the end of a module, together with every reference to it.
 * A type inside a message moves out of it. Returns null if the module already uses the name.
 */
export function moveToModule(draft: Draft, path: Path, target: number): { draft: Draft; path: Path } | null {
  const kind = path.split('/').at(-2) as 'messages' | 'enums';
  const item = getAt<Message | Enum>(draft, path)!;
  const module = draft.modules[target]!;
  if ([...module.messages, ...module.enums].some((other) => other.name === item.name)) {
    return null;
  }
  const list = `modules/${target}/${kind}`;
  const moved = updateAt<unknown[]>(removeAt(draft, path), list, (items) => [...items, item]);
  const to = `${list}/${getAt<unknown[]>(moved, list)!.length - 1}`;
  return { draft: renameReferences(moved, fullName(draft, path), fullName(moved, to)), path: to };
}

/**
 * The start of the names of the values of an enum: `NAV_MODE_` for `NavMode`.
 * `Text.UpperSnake` on the server has the same rule, for the zero value of a new enum.
 */
export const valuePrefix = (name: string) =>
  `${name.replace(/([a-z0-9])([A-Z])/g, '$1_$2').replace(/([A-Z])([A-Z][a-z])/g, '$1_$2').toUpperCase()}_`;

/** The start of the name of a new value. Empty if the enum has names of another style, such as those of an older system. */
export function newValuePrefix(item: Enum): string {
  const prefix = valuePrefix(item.name);
  const names = item.values.map((value) => value.name).filter(Boolean);
  return item.name && (names.length === 0 || names.some((name) => name.startsWith(prefix))) ? prefix : '';
}

/** Renames an enum. The names of its values follow, unless the enum is published. */
export function renameEnum(draft: Draft, path: Path, name: string, canRenameValues: boolean): Draft {
  const before = getAt<Enum>(draft, path)!;
  const prefix = valuePrefix(before.name);
  const renamed = rename(draft, path, 'name', name);
  return canRenameValues && before.name && name
    ? updateAt<Enum>(renamed, path, (item) => ({
        ...item,
        values: item.values.map((value) =>
          value.name.startsWith(prefix) ? { ...value, name: valuePrefix(name) + value.name.slice(prefix.length) } : value,
        ),
      }))
    : renamed;
}

/** The numbers of an enum that are published. They cannot change. */
export function publishedNumbers(published: Module[] | null, name: string): Set<number | null> {
  const old: Draft = { name: '', modules: published ?? [] };
  const type = allTypes(old).find((item) => item.kind === 'enum' && item.name === name);
  return new Set(type ? getAt<Enum>(old, type.path)?.values.map((value) => value.number) : []);
}

export interface Usage {
  /** Path of the message that contains the field. */
  path: Path;
  label: string;
}

/** The fields outside a type or module that use it. */
export function findUsages(draft: Draft, name: string): Usage[] {
  return allTypes(draft)
    .filter((type) => type.kind !== 'enum' && !isInside(type.name, name))
    .flatMap((type) =>
      (getAt<Message>(draft, type.path)?.fields ?? [])
        .filter((field) => isInside(field.type, name))
        .map((field) => ({ path: type.path, label: `${type.name}.${field.name}` })),
    );
}

export const newField = (values: Partial<Field> = {}): Field => ({
  name: '',
  number: null,
  type: 'double',
  cardinality: 'single',
  keyType: null,
  group: null,
  comment: '',
  deprecated: false,
  unit: '',
  min: null,
  max: null,
  ...values,
});

export const emptyInfo: MessageInfo = { source: '', target: '', rateHz: null, exchange: '', routingKey: '' };

/** Creates a structure. A message that is sent also has `info`. */
export const newMessage = (name: string, info: MessageInfo | null = null): Message => ({
  name,
  comment: '',
  deprecated: false,
  info,
  fields: [],
  groups: [],
  messages: [],
  enums: [],
  reserved: { numbers: [], names: [] },
});

/** The server adds the zero value of a new enum. */
export const newEnum = (name: string): Enum => ({
  name,
  comment: '',
  deprecated: false,
  values: [],
  reserved: { numbers: [], names: [] },
});

export const newModule = (name: string): Module => ({
  name,
  path: `proto/${name}/v1/${name}.proto`,
  owner: null,
  package: `${name}.v1`,
  header: '',
  comment: '',
  options: [],
  messages: [],
  enums: [],
});

/** What the user can add to a module or a message. */
export type NewItem = 'messages' | 'structures' | 'enums';

/** Finds a name that no neighbour uses. */
function freeName(base: string, used: string[]): string {
  let name = base;
  for (let index = 2; used.includes(name); index++) {
    name = `${base}${index}`;
  }
  return name;
}

/** Creates an element with a free name. Returns it with the path of the list that it belongs to. */
export function newItem(draft: Draft, parent: Path, kind: NewItem): { list: Path; index: number; item: Message | Enum } {
  const container = getAt<Module | Message>(draft, parent)!;
  const used = [...container.messages, ...container.enums].map((item) => item.name);
  return kind === 'enums'
    ? { list: `${parent}/enums`, index: container.enums.length, item: newEnum(freeName('NewEnum', used)) }
    : {
        list: `${parent}/messages`,
        index: container.messages.length,
        item: kind === 'messages' ? newMessage(freeName('NewMessage', used), emptyInfo) : newMessage(freeName('NewStructure', used)),
      };
}
