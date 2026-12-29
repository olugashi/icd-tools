import type { Draft, Issue, Module } from '../api/types';
import { type Path, rename, updateAt } from '../model/draft';
import { issueText, t } from '../texts';
import { FormField } from './common';
import { type Edit, issuesOf, Usages } from './Editor';

interface ModuleEditorProps {
  module: Module;
  path: Path;
  draft: Draft;
  edit: Edit;
  issues: Issue[];
  onDelete: () => void;
  onSelect: (path: Path) => void;
}

export function ModuleEditor({ module, path, draft, edit, issues, onDelete, onSelect }: ModuleEditorProps) {
  const set = (values: Partial<Module>) => edit((current) => updateAt<Module>(current, path, (item) => ({ ...item, ...values })));
  return (
    <article>
      <div className="title-row">
        <h1>{module.name}</h1>
        <button type="button" className="danger" onClick={onDelete}>
          {t('action.delete')}
        </button>
      </div>
      {issues.filter((issue) => issue.location === path).length > 0 && (
        <FormProblems issues={issues.filter((issue) => issue.location === path)} />
      )}
      <div className="form-grid">
        <FormField label={t('module.name')} value={module.name} issues={issuesOf(issues, path, 'name')} onCommit={(name) => set({ name: name.trim() })} />
        <FormField
          label={t('module.package')} value={module.package} issues={issuesOf(issues, path, 'package')}
          onCommit={(value) => edit((current) => rename(current, path, 'package', value.trim()))}
        />
        <FormField label={t('module.owner')} value={module.owner ?? ''} onCommit={(owner) => set({ owner: owner.trim() || null })} />
      </div>
      <FormField multiline label={t('type.comment')} value={module.comment} onCommit={(comment) => set({ comment })} />
      <FormField multiline label={t('module.header')} value={module.header} onCommit={(header) => set({ header })} />
      <dl className="facts">
        <dt>{t('module.path')}</dt>
        <dd>
          <code>{module.path}</code>
          {issuesOf(issues, path, 'path').length > 0 && <FormProblems issues={issuesOf(issues, path, 'path')} />}
        </dd>
        {module.options.length > 0 && (
          <>
            <dt>{t('module.options')}</dt>
            {module.options.map((option) => (
              <dd key={option.name}>
                <code>{`${option.name} = ${option.value}`}</code>
              </dd>
            ))}
          </>
        )}
      </dl>
      <Usages draft={draft} path={path} onSelect={onSelect} />
    </article>
  );
}

function FormProblems({ issues }: { issues: Issue[] }) {
  return issues.map((issue, index) => (
    <p key={index} className="problem">
      {issueText(issue)}
    </p>
  ));
}
