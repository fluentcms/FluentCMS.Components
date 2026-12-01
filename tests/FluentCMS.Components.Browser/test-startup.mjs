// node tests/FluentCMS.Components.Browser/test-startup.mjs [artifacts|environment|logging|console|kestrel]
import { spawnSync } from 'node:child_process';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { basename, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const cases = ['artifacts', 'environment', 'logging', 'console', 'kestrel'];
// Settings a parent may hold that would change the host the fixture starts, by case.
const inherited = {
  console: { Logging__Console__LogLevel__Default: 'Warning', Logging__Console__FormatterName: 'json' },
  // An address of TEST-NET-3, which no machine has, so a host that takes it fails to start on any system.
  kestrel: {
    Kestrel__Endpoints__Http__Url: 'http://203.0.113.1:5000',
    DOTNET_Kestrel__Endpoints__Http__Url: 'http://203.0.113.1:5000',
    ASPNETCORE_URLS: 'http://203.0.113.1:5000',
    DOTNET_Logging__Console__FormatterName: 'json',
  },
};
const selected = process.argv.slice(2);
const root = fileURLToPath(new URL('../../', import.meta.url));

for (const name of selected.length ? selected : cases) {
  if (!cases.includes(name)) throw new Error(`Unknown startup test: ${name}`);

  const mode = name === 'environment' ? 'Wasm' : 'Static';
  const env = {
    ...process.env,
    FLUENTCMS_MODES: mode.toLowerCase(),
    DOTNET_ENVIRONMENT: name === 'environment' ? 'Production' : 'Development',
    Logging__LogLevel__Default: name === 'logging' ? 'Warning' : 'Information',
    ...inherited[name],
  };
  const args = ['test', '--project', 'tests/FluentCMS.Components.Browser',
    '--filter-display-name', `*EveryModeBecomesWhatItsAddressNames(mode: ${mode})`,
    '--minimum-expected-tests', '1', '--output', 'Detailed'];
  const artifacts = name === 'artifacts' ? await mkdtemp(join(tmpdir(), 'gallery-')) : null;
  try {
    // A fresh configuration means a previous default-bin build cannot mask the bug.
    if (artifacts) args.push('--configuration', basename(artifacts), '--artifacts-path', artifacts);
    console.log(`[${name}] FLUENTCMS_MODES=${env.FLUENTCMS_MODES} DOTNET_ENVIRONMENT=${env.DOTNET_ENVIRONMENT} Logging__LogLevel__Default=${env.Logging__LogLevel__Default}`, inherited[name] ?? '');
    console.log('dotnet', args.map(arg => arg.includes(' ') ? `"${arg}"` : arg).join(' '));
    const result = spawnSync('dotnet', args, { cwd: root, env, stdio: 'inherit' });
    if (result.error) throw result.error;
    if (result.status !== 0) {
      process.exitCode = result.status ?? 1;
      break;
    }
  } finally {
    if (artifacts) await rm(artifacts, { recursive: true, force: true, maxRetries: 6, retryDelay: 200 });
  }
}
