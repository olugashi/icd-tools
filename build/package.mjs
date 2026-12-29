// Builds the folder that users copy to their computer. Usage: node build/package.mjs [win-x64|linux-x64]
import { execFileSync } from 'node:child_process';
import { copyFileSync, mkdirSync, realpathSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const runtime = process.argv[2] ?? 'win-x64';
const tools = { 'win-x64': 'win32-x64', 'linux-x64': 'linux-x64' }[runtime];
if (!tools) {
  throw new Error(`Unknown runtime: ${runtime}`);
}

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const ui = join(root, 'src', 'icd-ui');
const output = join(root, 'artifacts', 'IcdTools');
const run = (command, args, cwd = root) =>
  execFileSync(command, args, { cwd, stdio: 'inherit', shell: process.platform === 'win32' && command === 'npm' });

rmSync(output, { recursive: true, force: true });
run('npm', ['ci'], ui);
run('npm', ['run', 'build'], ui);
run('dotnet', [
  'publish', 'src/Icd.Host', '--configuration', 'Release', '--runtime', runtime, '--self-contained',
  '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:DebugType=none', '--output', output,
]);
run('node', [join(root, 'build', 'get-tools.mjs'), join(output, 'tools'), tools]);
for (const file of ['LICENSE', 'THIRD_PARTY_NOTICES.md']) {
  copyFileSync(join(root, file), join(output, file));
}

if (runtime === 'win-x64') {
  run('node', [join(root, 'build', 'get-git.mjs'), join(output, 'tools', 'git')]);
  copyFileSync(join(root, 'build', 'git-command-line.cmd'), join(output, 'git-command-line.cmd'));
}

// The licenses require their text in every copy. The license of buf is the same text as LICENSE, and Git includes its own.
const licenses = join(output, 'licenses');
const sdk = execFileSync('dotnet', ['--list-sdks'], { encoding: 'utf8' }).match(/\[(.*)[\\/]sdk\]/)[1];
mkdirSync(licenses);
copyFileSync(join(ui, 'node_modules', 'react', 'LICENSE'), join(licenses, 'react.txt'));
copyFileSync(join(realpathSync(sdk), 'LICENSE.txt'), join(licenses, 'dotnet.txt'));
copyFileSync(join(realpathSync(sdk), 'ThirdPartyNotices.txt'), join(licenses, 'dotnet-third-party.txt'));
console.log(`The package is ready: ${output}`);
