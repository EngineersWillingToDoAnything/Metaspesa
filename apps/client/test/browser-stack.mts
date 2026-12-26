import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const clientDirectory = fileURLToPath(new URL('../', import.meta.url));
const playwright = fileURLToPath(import.meta.resolve('@playwright/test/cli'));
const composeArgs = [
  'compose',
  '--env-file',
  '../browser-tests.env.defaults',
  '-f',
  '../compose.yaml',
  '-f',
  '../compose.browser-tests.yaml',
  '-p',
  `metaspesa-browser-tests-${process.pid}`,
];

function run(command: string, args: string[], env = process.env): number {
  const result = spawnSync(command, args, {
    cwd: clientDirectory,
    env,
    stdio: 'inherit',
  });
  if (result.error) {
    console.error(result.error.message);
  }
  return result.status ?? 1;
}

try {
  process.exitCode = run('docker', [
    ...composeArgs,
    'up',
    '--build',
    '--wait',
    '--wait-timeout',
    '120',
    'proxy',
  ]);
  if (process.exitCode === 0) {
    const args = process.argv.slice(2);
    if (
      !args.some(arg => arg === '--project' || arg.startsWith('--project='))
    ) {
      args.unshift('--project=firefox-e2e');
    }
    process.exitCode = run(process.execPath, [playwright, 'test', ...args], {
      ...process.env,
      PLAYWRIGHT_BASE_URL: 'http://localhost:3200',
      PLAYWRIGHT_START_SERVER: 'false',
    });
  }
  if (process.exitCode !== 0) {
    run('docker', [
      ...composeArgs,
      'logs',
      '--tail',
      '80',
      'proxy',
      'client',
      'server',
      'migrations',
    ]);
  }
} finally {
  const cleanup = run('docker', [...composeArgs, 'down', '--volumes']);
  process.exitCode ||= cleanup;
}
