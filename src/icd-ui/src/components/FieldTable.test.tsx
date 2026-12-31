import { fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it } from 'vitest';
import type { Draft, Field } from '../api/types';
import { newField, newMessage, newModule } from '../model/draft';
import { createTypeNames } from '../model/fieldTypes';
import { FieldTable } from './FieldTable';

/** Shows the table of oven.v1.Report and keeps the latest draft. */
function setup(fields: Field[]) {
  const result: { fields: Field[] } = { fields };
  const start: Draft = {
    name: 'Example',
    modules: [
      { ...newModule('common'), messages: [newMessage('Dough')] },
      { ...newModule('oven'), messages: [{ ...newMessage('Report'), fields }] },
    ],
  };
  function Host() {
    const [draft, setDraft] = useState(start);
    const message = draft.modules[1]!.messages[0]!;
    result.fields = message.fields;
    return (
      <FieldTable
        message={message} path="modules/1/messages/0" module="oven" types={createTypeNames(draft, 'oven')}
        edit={(change) => setDraft(change)}
        issues={[{ code: 'name.required', location: 'modules/1/messages/0/fields/1/name', parameters: [] }]}
      />
    );
  }
  render(<Host />);
  return result;
}

const fieldsNamed = (...names: string[]) => names.map((name, index) => newField({ name, number: index + 1 }));

describe('FieldTable', () => {
  it('adds a field with Enter in the last row, and moves the focus to it', async () => {
    const result = setup(fieldsNamed('a'));
    await userEvent.click(screen.getByLabelText('Name, row 1'));
    await userEvent.keyboard('{Enter}b{Tab}');

    expect(result.fields.map((field) => field.name)).toEqual(['a', 'b']);
  });

  it('restores a cell with Escape', async () => {
    const result = setup(fieldsNamed('a'));
    await userEvent.type(screen.getByLabelText('Name, row 1'), 'xyz{Escape}{Tab}');

    expect(result.fields[0]!.name).toBe('a');
  });

  it('moves and deletes rows with the keyboard, and keeps their numbers', async () => {
    const result = setup(fieldsNamed('a', 'b', 'c'));
    await userEvent.click(screen.getByLabelText('Name, row 1'));
    await userEvent.keyboard('{Alt>}{ArrowDown}{/Alt}');
    expect(result.fields.map((field) => `${field.name}${field.number}`)).toEqual(['b2', 'a1', 'c3']);

    await userEvent.keyboard('{Control>}{Delete}{/Control}');
    expect(result.fields.map((field) => field.name)).toEqual(['b', 'c']);
  });

  it('pastes rows from a spreadsheet and adds missing fields', () => {
    const result = setup(fieldsNamed('a'));
    fireEvent.paste(screen.getByLabelText('Name, row 1'), {
      clipboardData: { getData: () => 'temperature\tdecimal\tOne\t°C\t0\t350\tOf the air\r\nplace\tdough\tList\r\n' },
    });

    expect(result.fields).toMatchObject([
      { name: 'temperature', number: 1, type: 'double', unit: '°C', min: 0, max: 350, comment: 'Of the air' },
      { name: 'place', number: null, type: 'common.v1.Dough', cardinality: 'list' },
    ]);
  });

  it('chooses a type from another module', async () => {
    const result = setup(fieldsNamed('a'));
    await userEvent.click(screen.getByLabelText('Type, row 1'));
    await userEvent.click(screen.getByRole('button', { name: 'common' }));
    await userEvent.click(screen.getByText('common.v1.Dough'));

    expect(result.fields[0]!.type).toBe('common.v1.Dough');
  });

  it('searches the types with the keyboard', async () => {
    const result = setup(fieldsNamed('a'));
    const cell = screen.getByLabelText('Type, row 1');
    await userEvent.clear(cell);
    await userEvent.type(cell, 'common dou{ArrowDown}{Enter}');

    expect(result.fields[0]!.type).toBe('common.v1.Dough');
    expect(cell).toHaveProperty('value', 'common.v1.Dough');
  });

  it('does not accept text as a minimum', async () => {
    const result = setup(fieldsNamed('a'));
    const cell = screen.getByLabelText('Min, row 1');
    await userEvent.type(cell, 'abc{Tab}');

    expect(result.fields[0]!.min).toBeNull();
    expect(cell.getAttribute('aria-invalid')).toBe('true');
  });

  it('shows a problem under its row', () => {
    setup([...fieldsNamed('a'), newField()]);

    expect(screen.getByText('Enter a name.')).toBeTruthy();
    expect(screen.getByLabelText('Name, row 2').getAttribute('aria-invalid')).toBe('true');
    expect(screen.getByLabelText('Name, row 1').getAttribute('aria-invalid')).toBeNull();
  });
});
