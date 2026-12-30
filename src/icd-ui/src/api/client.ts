import type { AppState, Check, Comparison, DocumentResult, Draft, ExportOptions, Folder, Issue, Project, ProjectSummary } from './types';

/** A request that the server refused, with the reasons. */
export class ApiError extends Error {
  constructor(
    readonly issues: Issue[],
  ) {
    super(issues.map((issue) => issue.code).join(', '));
  }

  has(code: string) {
    return this.issues.some((issue) => issue.code === code);
  }
}

/** The reasons why a request failed, for every kind of error. */
export const toIssues = (error: unknown): Issue[] =>
  error instanceof ApiError ? error.issues : [{ code: 'server.failed', location: '', parameters: [String(error)] }];

async function send<T>(method: string, path: string, body?: unknown): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new ApiError([{ code: 'server.unreachable', location: '', parameters: [] }]);
  }

  if (response.ok) {
    return (response.status === 204 ? undefined : await response.json()) as T;
  }

  const content = await response.json().catch(() => null);
  throw new ApiError(
    content?.errors ?? [{ code: 'server.failed', location: '', parameters: [String(response.status)] }],
  );
}

let openDirectory = '';

/** Repeats a request if the program was restarted and no longer knows which project is open. */
async function withProject<T>(request: () => Promise<T>): Promise<T> {
  try {
    return await request();
  } catch (error) {
    if (!(error instanceof ApiError && error.has('project.none_open') && openDirectory)) {
      throw error;
    }
    await send('POST', '/project/open', { directory: openDirectory });
    return request();
  }
}

export const api = {
  state: () => send<AppState>('GET', '/state'),
  folders: (path?: string) => send<Folder>('GET', `/folders${path ? `?path=${encodeURIComponent(path)}` : ''}`),
  createFolder: (parent: string, name: string) => send<Folder>('POST', '/folders', { parent, name }),
  setRoot: (path: string) => send<void>('PUT', '/root', { path }),
  projects: () => send<ProjectSummary[]>('GET', '/projects'),
  setRemoved: (directory: string, removed: boolean) => send<void>('PUT', '/projects/removed', { directory, removed }),
  create: (directory: string, name: string) => send<{ path: string }>('POST', '/projects', { directory, name }),
  open: async (directory: string) => {
    const project = await send<Project>('POST', '/project/open', { directory });
    openDirectory = project.directory;
    return project;
  },
  close: () => send<void>('POST', '/project/close', {}),
  reload: () => withProject(() => send<Project>('GET', '/project')),
  check: (draft: Draft) => withProject(() => send<Check>('POST', '/project/check', { draft })),
  save: (draft: Draft, revision: string) =>
    withProject(() => send<Project>('PUT', '/project', { draft, revision })),
  importFiles: (files: { name: string; content: string }[], revision: string) =>
    withProject(() => send<Project>('POST', '/project/import', { files, revision })),
  include: (path: string, name: string, revision: string) =>
    withProject(() => send<Project>('POST', '/project/include', { path, name, revision })),
  compare: (draft: Draft, directory: string) => send<Comparison>('POST', '/project/compare', { draft, directory }),
  createDocuments: () => withProject(() => send<DocumentResult>('POST', '/project/documents', {})),
  exportOptions: () => withProject(() => send<ExportOptions>('GET', '/project/export')),
  export: (folder: string, languages: string[]) =>
    withProject(() => send<{ folder: string }>('POST', '/project/export', { folder, languages })),
  publish: (version: string, revision: string) =>
    withProject(() => send<Project>('POST', '/project/publish', { version, revision })),
};
