import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { expect, it } from 'vitest';
import type { Draft } from '../api/types';
import { newEnum, newModule } from '../model/draft';
import { EnumEditor } from './EnumEditor';

function start(...names: string[]) {
  const values = names.map((name, number) => ({ name, number, comment: '', deprecated: false }));
  let latest: Draft = { name: 'Example', modules: [{ ...newModule('common'), enums: [{ ...newEnum('UnitType'), values }] }] };
  function Host() {
    const [draft, setDraft] = useState(latest);
    latest = draft;
    return (
      <EnumEditor
        item={draft.modules[0]!.enums[0]!} path="modules/0/enums/0" draft={draft} published={null}
        edit={(change) => setDraft(change)} issues={[]} onDelete={() => {}} onSelect={() => {}}
      />
    );
  }
  render(<Host />);
  return () => latest.modules[0]!.enums[0]!.values.map((value) => value.name);
}

it('starts the name of a new value with the name of the enum', async () => {
  const names = start('UNIT_TYPE_NONE');

  await userEvent.click(screen.getByText('Add value'));
  await userEvent.keyboard('METER{Enter}FOOT{Enter}');

  // The last row has only the start of a name, so it still needs one.
  expect(names()).toEqual(['UNIT_TYPE_NONE', 'UNIT_TYPE_METER', 'UNIT_TYPE_FOOT', '']);
  expect(screen.getByDisplayValue('UNIT_TYPE_')).toBeTruthy();
});

it('accepts a pasted full name', async () => {
  const names = start('UNIT_TYPE_NONE');

  await userEvent.click(screen.getByText('Add value'));
  await userEvent.paste('UNIT_TYPE_METER');
  await userEvent.tab();

  expect(names()).toEqual(['UNIT_TYPE_NONE', 'UNIT_TYPE_METER']);
});

it('does not mix styles in an enum whose values have no prefix', async () => {
  const names = start('NONE', 'METER');

  await userEvent.click(screen.getByText('Add value'));
  await userEvent.keyboard('FOOT{Enter}');

  expect(names()).toEqual(['NONE', 'METER', 'FOOT', '']);
});
