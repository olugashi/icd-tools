import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { expect, it } from 'vitest';
import type { Draft } from '../api/types';
import { allTypes, emptyInfo, newMessage, newModule } from '../model/draft';
import { createTypeNames } from '../model/fieldTypes';
import { MessageEditor } from './MessageEditor';

it('changes a message to a structure and back, without losing who sends it', async () => {
  let latest: Draft = {
    name: 'Example',
    modules: [{ ...newModule('nav'), messages: [newMessage('Report', { ...emptyInfo, source: 'gps' })] }],
  };
  function Host() {
    const [draft, setDraft] = useState(latest);
    latest = draft;
    return (
      <MessageEditor
        message={draft.modules[0]!.messages[0]!} path="modules/0/messages/0" draft={draft} edit={(change) => setDraft(change)}
        types={createTypeNames(draft, 'nav')} issues={[]} onDelete={() => {}} onSelect={() => {}}
      />
    );
  }
  render(<Host />);
  await userEvent.selectOptions(screen.getByLabelText('Kind'), 'structure');

  expect(latest.modules[0]!.messages[0]!.info).toBeNull();
  expect(allTypes(latest)[0]!.kind).toBe('structure');
  expect(screen.queryByLabelText('Sent by')).toBeNull();

  await userEvent.selectOptions(screen.getByLabelText('Kind'), 'message');
  expect(latest.modules[0]!.messages[0]!.info).toEqual({ ...emptyInfo, source: 'gps' });
});
