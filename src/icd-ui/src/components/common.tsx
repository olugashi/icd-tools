import { type ReactNode, useEffect, useId, useRef, useState } from 'react';
import { ApiError } from '../api/client';
import type { Issue } from '../api/types';
import { issueText, t } from '../texts';

export const toIssues = (error: unknown): Issue[] =>
  error instanceof ApiError ? error.issues : [{ code: 'server.failed', location: '', parameters: [String(error)] }];

export function Problems({ issues }: { issues: Issue[] }) {
  return issues.length === 0 ? null : (
    <div className="message error" role="alert">
      {issues.map((issue, index) => (
        <p key={index}>{issueText(issue)}</p>
      ))}
    </div>
  );
}

interface DialogProps {
  title: string;
  children: ReactNode;
  /** The buttons that do something. Cancel is always there. */
  actions?: ReactNode;
  cancel?: string;
  onClose: () => void;
}

export function Dialog({ title, children, actions, cancel, onClose }: DialogProps) {
  const ref = useRef<HTMLDialogElement>(null);
  const id = useId();
  useEffect(() => {
    const dialog = ref.current!;
    dialog.showModal();
    return () => dialog.close();
  }, []);
  return (
    <dialog
      ref={ref}
      aria-labelledby={id}
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
    >
      <h2 id={id}>{title}</h2>
      <div className="dialog-body">{children}</div>
      <div className="dialog-actions">
        <button type="button" onClick={onClose}>
          {cancel ?? t('action.cancel')}
        </button>
        {actions}
      </div>
    </dialog>
  );
}

interface TextInputProps {
  value: string;
  label: string;
  onCommit: (value: string) => void;
  invalid?: boolean;
  multiline?: boolean;
  /** Returns a message if the text is not acceptable. The text is then not committed. */
  check?: (value: string) => string | null;
  className?: string;
  describedBy?: string;
  data?: Record<`data-${string}`, string | number>;
}

/** A text box that reports its value on Enter or when the focus leaves it. Escape restores the last value. */
export function TextInput(props: TextInputProps) {
  const { value, label, onCommit, invalid, multiline, check, className, describedBy, data } = props;
  const [text, setText] = useState(value);
  const [previous, setPrevious] = useState(value);
  if (value !== previous) {
    setPrevious(value);
    setText(value);
  }

  const problem = check?.(text) ?? null;
  const commit = () => {
    if (text !== value && !problem) {
      onCommit(text);
      // The parent may keep its value, for example when it does not understand the text.
      setText(value);
    }
  };
  const common = {
    value: text,
    'aria-label': label,
    'aria-invalid': invalid || problem !== null || undefined,
    'aria-describedby': describedBy,
    title: problem ?? undefined,
    className,
    spellCheck: multiline ?? false,
    autoComplete: 'off',
    onBlur: commit,
    // Undo belongs to the browser while the text is not accepted yet.
    'data-uncommitted': text !== value || undefined,
    ...data,
  };
  return multiline ? (
    <textarea
      {...common}
      rows={Math.min(8, Math.max(2, text.split('\n').length))}
      onChange={(event) => setText(event.target.value)}
    />
  ) : (
    <input
      {...common}
      type="text"
      onChange={(event) => setText(event.target.value)}
      onKeyDown={(event) => {
        if (event.key === 'Enter') {
          commit();
        } else if (event.key === 'Escape' && text !== value) {
          event.stopPropagation();
          setText(value);
        }
      }}
    />
  );
}

interface FieldRowProps extends Omit<TextInputProps, 'describedBy' | 'invalid'> {
  issues?: Issue[];
  hint?: string;
}

/** A labelled text box with its hint and problems. */
export function FormField({ issues = [], hint, ...input }: FieldRowProps) {
  const id = useId();
  return (
    <div className="form-field">
      <span className="label" aria-hidden="true">
        {input.label}
      </span>
      <TextInput {...input} invalid={issues.length > 0} describedBy={hint || issues.length > 0 ? id : undefined} />
      <div id={id}>
        {hint && <p className="hint">{hint}</p>}
        {issues.map((issue, index) => (
          <p key={index} className="problem">
            {issueText(issue)}
          </p>
        ))}
      </div>
    </div>
  );
}
