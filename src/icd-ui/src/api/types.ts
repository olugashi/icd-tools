// Mirrors src/Icd.Core/Model/IcdModel.cs and src/Icd.Host/Api/Contracts.cs.

export type Cardinality = 'single' | 'optional' | 'list' | 'map';

export interface Field {
  name: string;
  number: number | null;
  type: string;
  cardinality: Cardinality;
  keyType: string | null;
  group: string | null;
  comment: string;
  deprecated: boolean;
  unit: string;
  min: number | null;
  max: number | null;
}

export interface NumberRange {
  from: number;
  to: number;
}

export interface Reserved {
  numbers: NumberRange[];
  names: string[];
}

export interface MessageInfo {
  source: string;
  target: string;
  rateHz: number | null;
  exchange: string;
  routingKey: string;
}

export interface Message {
  name: string;
  comment: string;
  deprecated: boolean;
  /** How the message is sent, or null for a structure. */
  info: MessageInfo | null;
  fields: Field[];
  groups: { name: string; comment: string }[];
  messages: Message[];
  enums: Enum[];
  reserved: Reserved;
}

export interface EnumValue {
  name: string;
  number: number | null;
  comment: string;
  deprecated: boolean;
}

export interface Enum {
  name: string;
  comment: string;
  deprecated: boolean;
  values: EnumValue[];
  reserved: Reserved;
}

export interface Module {
  name: string;
  path: string;
  owner: string | null;
  package: string;
  header: string;
  comment: string;
  options: { name: string; value: string }[];
  messages: Message[];
  enums: Enum[];
}

export interface Draft {
  name: string;
  modules: Module[];
}

export interface Issue {
  code: string;
  location: string;
  parameters: string[];
}

export interface GitStatus {
  result: 'ok' | 'notARepository' | 'gitMissing' | 'failed';
  branch: string | null;
  ahead: number;
  behind: number;
  lastFetch: string | null;
  changed: string[] | null;
  conflicts: string[] | null;
  error: string | null;
  decision: 'open' | 'confirm' | 'refuse';
}

export type Impact = 'documentation' | 'addition' | 'breaking';

export interface Change {
  code: string;
  impact: Impact;
  module: string;
  path: string;
  before: string | null;
  after: string | null;
}

export interface Check {
  draft: Draft;
  errors: Issue[];
  warnings: Issue[];
  previews: Record<string, string>;
  changes: Change[];
  suggestedVersion: string;
}

export interface Project {
  directory: string;
  version: string;
  revision: string;
  published: Module[] | null;
  loadWarnings: Issue[];
  git: GitStatus;
  check: Check;
}

export interface DocumentResult {
  folder: string;
  files: string[];
  /** Reasons why some files are missing. */
  warnings: Issue[];
}

export interface ExportOptions {
  version: string;
  /** The folder of the last export. */
  folder: string | null;
  languages: { id: string; name: string; package: string }[];
}

export interface ProjectSummary {
  directory: string;
  folder: string;
  name: string | null;
  version: string | null;
  modules: number;
  git: GitStatus;
  errors: Issue[];
}

export interface AppState {
  root: string | null;
  openProject: string | null;
  bufVersion: string | null;
  gitFound: boolean;
}

export interface Folder {
  path: string;
  parent: string | null;
  folders: string[];
}

export interface Comparison {
  name: string;
  version: string;
  changes: Change[];
}
