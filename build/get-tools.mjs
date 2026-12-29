// Downloads buf into the "tools" folder. Usage: node build/get-tools.mjs [folder] [platform-architecture]
import { execFileSync } from 'node:child_process';
import { chmodSync, copyFileSync, mkdirSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const version = '1.76.0';
const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const target = resolve(process.argv[2] ?? join(root, 'tools'));
const system = process.argv[3] ?? `${process.platform}-${process.arch}`;
// The buf packages use the name "aarch64" on Linux.
const packageName = `@bufbuild/buf-${system.replace('linux-arm64', 'linux-aarch64')}`;
const executable = system.startsWith('win32') ? 'buf.exe' : 'buf';

const temporary = mkdtempSync(join(tmpdir(), 'icd-tools-'));
try {
  // npm checks the integrity of the package. On Windows it is a script, so it needs a shell.
  const output = execFileSync('npm', ['pack', `${packageName}@${version}`, '--json'], {
    cwd: temporary, encoding: 'utf8', shell: process.platform === 'win32',
  });
  execFileSync('tar', ['-xzf', JSON.parse(output)[0].filename], { cwd: temporary });
  mkdirSync(target, { recursive: true });
  copyFileSync(join(temporary, 'package', 'bin', executable), join(target, executable));
  chmodSync(join(target, executable), 0o755);
  console.log(`buf ${version} for ${system} is in ${target}`);
} finally {
  rmSync(temporary, { recursive: true, force: true });
}
