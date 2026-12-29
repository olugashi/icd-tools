// Downloads MinGit, the small edition of Git for Windows, into a folder. Usage: node build/get-git.mjs <folder>
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

const version = '2.56.1';
const sha256 = '4a92850b6e917da4fd010669b614b55dccf5b0ec333a534cc4be4700dfefdafd';
const url = `https://github.com/git-for-windows/git/releases/download/v${version}.windows.1/MinGit-${version}-64-bit.zip`;

const target = resolve(process.argv[2]);
const response = await fetch(url);
if (!response.ok) {
  throw new Error(`${url}: ${response.status}`);
}
const content = Buffer.from(await response.arrayBuffer());
const actual = createHash('sha256').update(content).digest('hex');
if (actual !== sha256) {
  throw new Error(`MinGit has the hash ${actual}, but ${sha256} was expected.`);
}

const temporary = mkdtempSync(join(tmpdir(), 'icd-tools-'));
try {
  const archive = join(temporary, 'mingit.zip');
  writeFileSync(archive, content);
  rmSync(target, { recursive: true, force: true });
  mkdirSync(target, { recursive: true });
  if (process.platform === 'win32') {
    // Name the tar of Windows. The tar of Git, which can come first on the PATH, cannot read zip files.
    execFileSync(join(process.env.SystemRoot, 'System32', 'tar.exe'), ['-xf', archive, '-C', target]);
  } else {
    execFileSync('unzip', ['-q', archive, '-d', target]);
  }
  console.log(`MinGit ${version} is in ${target}`);
} finally {
  rmSync(temporary, { recursive: true, force: true });
}
