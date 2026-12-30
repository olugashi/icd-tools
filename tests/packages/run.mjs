// Exports the example, builds its packages, and sends a message from C# to Python. Requirement ICD-031.
// Build the solution first. Usage: node tests/packages/run.mjs [csharp] [python]
import { execFileSync, spawn } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const languages = process.argv.length > 2 ? process.argv.slice(2) : ['csharp', 'python'];
const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, '..', '..');
const work = mkdtempSync(join(tmpdir(), 'icd-packages-'));
const [project, target, message] = ['ground-station', 'packages', 'message.bin'].map((name) => join(work, name));
const url = 'http://127.0.0.1:8124';
const run = (command, args, cwd = work) => execFileSync(command, args, { cwd, stdio: 'inherit' });

async function send(method, path, body) {
  const response = await fetch(`${url}/api${path}`, {
    method, headers: { 'Content-Type': 'application/json' }, body: body && JSON.stringify(body),
  });
  if (!response.ok) {
    throw new Error(`${method} ${path}: ${await response.text()}`);
  }
  return response.json();
}

cpSync(join(root, 'examples', 'ground-station'), project, { recursive: true });
run('git', ['init', '--quiet', project]);
run('git', ['init', '--quiet', target]);

const program = join(root, 'src', 'Icd.Host', 'bin', 'Debug', 'net10.0', 'IcdTools.dll');
const server = spawn('dotnet', [program, '--port', '8124', '--browser', 'false'], {
  env: { ...process.env, ICD_TOOLS_SETTINGS: join(work, 'settings.json') }, stdio: 'inherit',
});
try {
  for (let attempt = 0; !(await fetch(`${url}/api/state`).catch(() => null)); attempt++) {
    if (attempt === 60) {
      throw new Error('icd-tools did not start.');
    }
    await new Promise((resolve) => setTimeout(resolve, 500));
  }
  await send('POST', '/project/open', { directory: project, confirmed: true });
  await send('POST', '/project/export', { folder: target, languages });
} finally {
  server.kill();
}

if (languages.includes('csharp')) {
  const source = join(target, 'csharp');
  run('dotnet', ['pack', '--configuration', 'Release', '--output', 'dist'], source);
  const consumer = join(work, 'consumer');
  cpSync(join(here, 'csharp'), consumer, { recursive: true });
  // A separate package folder, so that an older build of the same version is not used.
  run('dotnet', [
    'build', consumer, '--output', join(work, 'program'), `-p:RestoreAdditionalProjectSources=${join(source, 'dist')}`,
    `-p:RestorePackagesPath=${join(work, 'nuget')}`,
  ]);
  run('dotnet', [join(work, 'program', 'Consumer.dll'), message]);
  console.log('OK: a C# program uses the NuGet package');
}

if (languages.includes('python')) {
  const source = join(target, 'python');
  const environment = join(work, 'venv');
  run(process.platform === 'win32' ? 'python' : 'python3', ['-m', 'venv', environment]);
  const python = process.platform === 'win32' ? join(environment, 'Scripts', 'python.exe') : join(environment, 'bin', 'python');
  mkdirSync(join(source, 'dist'));
  run(python, ['-m', 'pip', 'wheel', '.', '--quiet', '--no-deps', '--wheel-dir', 'dist'], source);
  const [wheel] = readdirSync(join(source, 'dist'));
  run(python, ['-m', 'pip', 'install', '--quiet', join(source, 'dist', wheel)]);
  if (existsSync(message)) {
    run(python, [join(here, 'python', 'check.py'), message]);
  } else {
    run(python, ['-c', 'from ground_station_icd.navigation.v1 import navigation_pb2; print(navigation_pb2.PositionReport(speed=1))']);
  }
  console.log(`OK: ${wheel} works`);
}

rmSync(work, { recursive: true, force: true, maxRetries: 5 });
