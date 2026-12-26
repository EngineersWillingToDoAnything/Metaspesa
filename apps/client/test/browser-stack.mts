import { spawn, type ChildProcess } from 'node:child_process';
import { constants } from 'node:os';
import { fileURLToPath } from 'node:url';

const clientDirectory = fileURLToPath(new URL('../', import.meta.url));
const playwright = fileURLToPath(import.meta.resolve('@playwright/test/cli'));
const project = `metaspesa-browser-tests-${process.pid}`;
const composeArgs = [
  'compose',
  '--env-file',
  '../browser-tests.env.defaults',
  '-f',
  '../compose.yaml',
  '-f',
  '../compose.browser-tests.yaml',
  '-p',
  project,
];
const composeEnv = { ...process.env };
for (const key of Object.keys(composeEnv)) {
  if (key.toUpperCase().startsWith('POSTGRES_')) {
    delete composeEnv[key];
  }
}
const signalExitCodeOffset = 128;

let activeChild: ChildProcess | undefined;
let interruptionCode: number | undefined;
let cleaningUp = false;

function run(command: string, args: string[], env: NodeJS.ProcessEnv) {
  return new Promise<number>(resolve => {
    const child = spawn(command, args, {
      cwd: clientDirectory,
      env,
      stdio: 'inherit',
    });
    activeChild = child;
    child.on('error', error => console.error(error.message));
    child.once('close', code => {
      activeChild = undefined;
      resolve(code ?? 1);
    });
  });
}

function compose(...args: string[]) {
  return run('docker', [...composeArgs, ...args], composeEnv);
}

function interrupt(signal: 'SIGINT' | 'SIGTERM') {
  if (interruptionCode !== undefined) {
    return;
  }
  interruptionCode = signalExitCodeOffset + constants.signals[signal];
  if (!cleaningUp) {
    activeChild?.kill(signal);
  }
}

const onInterrupt = () => interrupt('SIGINT');
const onTerminate = () => interrupt('SIGTERM');
process.on('SIGINT', onInterrupt);
process.on('SIGTERM', onTerminate);

console.log(`Starting browser-test Compose project ${project}`);
try {
  process.exitCode = await compose(
    'up',
    '--build',
    '--wait',
    '--wait-timeout',
    '120',
    'proxy',
  );
  if (process.exitCode === 0 && interruptionCode === undefined) {
    const args = process.argv.slice(2);
    if (
      !args.some(arg => arg === '--project' || arg.startsWith('--project='))
    ) {
      args.unshift('--project=firefox-e2e');
    }
    process.exitCode = await run(
      process.execPath,
      [playwright, 'test', ...args],
      {
        ...process.env,
        PLAYWRIGHT_BASE_URL: 'http://localhost:3200',
        PLAYWRIGHT_START_SERVER: 'false',
      },
    );
  }
  if (process.exitCode !== 0 && interruptionCode === undefined) {
    await compose(
      'logs',
      '--tail',
      '80',
      'proxy',
      'client',
      'server',
      'migrations',
    );
  }
} finally {
  cleaningUp = true;
  const cleanup = await compose('down', '--volumes');
  process.exitCode = interruptionCode ?? (process.exitCode || cleanup);
  process.off('SIGINT', onInterrupt);
  process.off('SIGTERM', onTerminate);
}
