import { spawn, type ChildProcess } from 'node:child_process';
import { constants } from 'node:os';
import { fileURLToPath } from 'node:url';

const clientDirectory = fileURLToPath(new URL('../', import.meta.url));
const playwright = fileURLToPath(import.meta.resolve('@playwright/test/cli'));
const project = `metaspesa-browser-tests-${process.pid}`;
const frontendOrigin = 'http://localhost:3200';
const apiOrigin = 'http://localhost:3201';
const runnerArgs = process.argv.slice(2);
const reuseImages = runnerArgs.includes('--reuse-images');
const playwrightArgs = runnerArgs.filter(arg => arg !== '--reuse-images');
const [mode] = playwrightArgs;
const separateOrigins = mode === '--separate-origins';
const bothProjects = mode === '--both-projects';
if (separateOrigins || bothProjects) {
  playwrightArgs.shift();
}
const projectOption = (arg: string) =>
  arg === '--project' || arg.startsWith('--project=');
const projectOptions = playwrightArgs.filter(projectOption);
const [option] = projectOptions;
if (
  projectOptions.length > 1 ||
  ((separateOrigins || bothProjects) && option)
) {
  throw new Error('Select one Firefox project per seeded stack.');
}
let browserProject = 'firefox-e2e';
if (option) {
  const index = playwrightArgs.findIndex(projectOption);
  const name =
    option === '--project'
      ? playwrightArgs[index + 1]
      : option.slice('--project='.length);
  if (name !== 'firefox-e2e' && name !== 'firefox-visual') {
    throw new Error('Select firefox-e2e or firefox-visual.');
  }
  browserProject = name;
  playwrightArgs.splice(index, option === '--project' ? 2 : 1);
}
if (separateOrigins) {
  playwrightArgs.unshift('--grep', '@identity-smoke');
}

const composeArgs = [
  'compose',
  '--env-file',
  '../browser-tests.env.defaults',
  '-f',
  '../compose.yaml',
  '-f',
  '../compose.browser-tests.yaml',
  ...(separateOrigins
    ? ['-f', '../compose.browser-tests.separate-origins.yaml']
    : []),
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

async function runProject(name: string, build: boolean) {
  let exitCode = 0;
  let canReuseImages = false;
  console.log(`Starting ${name} in browser-test Compose project ${project}`);
  try {
    exitCode = await compose(
      'up',
      build ? '--build' : '--no-build',
      '--wait',
      '--wait-timeout',
      '120',
      'proxy',
    );
    if (exitCode === 0 && interruptionCode === undefined) {
      canReuseImages = true;
      exitCode = await run(
        process.execPath,
        [
          playwright,
          'test',
          ...playwrightArgs,
          `--project=${name}`,
          ...(bothProjects ? [`--output=test-results/${name}`] : []),
        ],
        {
          ...process.env,
          ...(bothProjects && {
            PLAYWRIGHT_HTML_OPEN: 'never',
            PLAYWRIGHT_HTML_OUTPUT_DIR: `playwright-report/${name}`,
          }),
          PLAYWRIGHT_API_ORIGIN: separateOrigins ? apiOrigin : frontendOrigin,
          PLAYWRIGHT_BASE_URL: frontendOrigin,
          PLAYWRIGHT_START_SERVER: 'false',
        },
      );
    }
    if (exitCode !== 0 && interruptionCode === undefined) {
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
    cleaningUp = false;
    canReuseImages &&= cleanup === 0;
    exitCode = interruptionCode ?? (exitCode || cleanup);
  }
  return { canReuseImages, exitCode };
}

try {
  const first = await runProject(browserProject, !reuseImages);
  process.exitCode = first.exitCode;
  if (bothProjects && first.canReuseImages && interruptionCode === undefined) {
    const visual = await runProject('firefox-visual', false);
    process.exitCode ||= visual.exitCode;
  }
} finally {
  process.exitCode = interruptionCode ?? process.exitCode;
  process.off('SIGINT', onInterrupt);
  process.off('SIGTERM', onTerminate);
}
