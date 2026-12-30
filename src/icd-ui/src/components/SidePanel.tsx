import type { ReactNode } from 'react';
import type { Issue } from '../api/types';
import { isUnlisted } from '../model/issues';
import { t } from '../texts';
import { ChangesPanel } from './ChangesPanel';
import { ProblemsPanel } from './ProblemsPanel';
import type { DraftModel } from './useDraft';

const tabs = ['preview', 'type', 'problems', 'changes'] as const;
export type Tab = (typeof tabs)[number];

interface SidePanelProps {
  model: DraftModel;
  tab: Tab;
  busy: boolean;
  /** The file of the selected module, if a module is selected. */
  file: string | undefined;
  /** What is inside the type of the selected field. */
  type: ReactNode;
  onTab: (tab: Tab) => void;
  onSelect: (issue: Issue) => void;
  /** Returns false if nothing was published, because the user must decide something first. */
  onPublish: (version: string) => Promise<boolean>;
}

/** Shows the file, the problems and the changes of the draft. */
export function SidePanel({ model, tab, busy, file, type, onTab, onSelect, onPublish }: SidePanelProps) {
  const { project, draft, check, dirty } = model;
  const hasErrors = check.errors.length > 0;
  const count = check.errors.length + check.warnings.length;
  return (
    <aside className="side">
      <div className="tabs" role="tablist">
        {tabs.map((name) => (
          <button
            key={name} type="button" role="tab" id={`tab-${name}`} aria-selected={tab === name}
            aria-controls="side-panel" onClick={() => onTab(name)}
          >
            {t(`panel.${name}`)}
            {name === 'problems' && count > 0 && (
              <span className={hasErrors ? 'badge error' : 'badge'}>{count}</span>
            )}
            {name === 'changes' && check.changes.length > 0 && <span className="badge">{check.changes.length}</span>}
          </button>
        ))}
      </div>
      <div id="side-panel" role="tabpanel" aria-labelledby={`tab-${tab}`}>
        {tab === 'preview' &&
          (file !== undefined ? (
            <pre className="preview" tabIndex={0}>
              {check.previews[file]}
            </pre>
          ) : (
            <p className="hint">{t('preview.none')}</p>
          ))}
        {tab === 'type' && type}
        {tab === 'problems' && (
          <ProblemsPanel
            draft={draft} errors={check.errors} warnings={check.warnings}
            loadWarnings={project.loadWarnings.filter((issue) => !isUnlisted(issue))} onSelect={onSelect}
          />
        )}
        {tab === 'changes' && (
          <ChangesPanel
            draft={draft} check={check} version={project.published ? project.version : null}
            unsaved={dirty} blocked={hasErrors ? t('publish.fix_first') : null} busy={busy || model.pending}
            onPublish={onPublish}
          />
        )}
      </div>
    </aside>
  );
}
