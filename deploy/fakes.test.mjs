// Slice 36: the fake `docker`, `age` and `curl` that backup.test.mjs and restore.test.mjs put on PATH. CI's e2e job runs
// the same scripts against the real stack; these fakes exist to make single steps fail. Holds no test itself; the name marks it as test code for SonarCloud.
import { createHash } from 'node:crypto';
import { chmodSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { delimiter, dirname, join } from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

export const sha256 = (data) => createHash('sha256').update(data).digest('hex');
/** A Windows path as Git Bash writes it: tar would take the "C:" of C:/... for a host name. */
export const bashPath = (path) => path.replace(/^([A-Za-z]):/, (_, drive) => `/${drive.toLowerCase()}`).replaceAll('\\', '/');
export const scriptPath = (name) => bashPath(fileURLToPath(new URL(name, import.meta.url)));

// State lives in files next to the fake. fail.txt holds one word per step that must fail. Volumes are folders.
const DOCKER = `#!/usr/bin/env bash
dir="$(cd "$(dirname "$0")" && pwd)"
echo "docker $*" >> "$dir/calls.log"
fails() { grep -qx "$1" "$dir/fail.txt"; }
has() { [[ " $args " == *" $1 "* ]]; }
args="$*"
case "$1" in
  ps)
    fails ps && exit 1
    service="$(printf '%s\\n' "$@" | sed -n 's/^label=com.docker.compose.service=//p')"
    grep -qx "$service" "$dir/containers.txt" && echo "id-$service"
    exit 0 ;;
  volume)
    wanted="$(printf '%s\\n' "$@" | sed -n 's/^name=//p')"
    ls "$dir/volumes" | grep -E -- "\${wanted:-.}" ;;
  inspect)
    case "$args" in
      *Config.Env*) cat "$dir/api.env" ;;
      *compose.project*) echo coresuite ;;
      *) echo image-id ;;
    esac ;;
  exec)
    case "$args" in
      *pg_dump*) fails pg_dump && { printf 'half a dump'; exit 1; }; cat "$dir/db.dump" ;;
      *--data-only*) cat > /dev/null; cat "$dir/dump.sql" ;;
      *pg_restore*)
        cat > "$dir/loaded.dump"
        fails pg_restore && { printf 'pg_restore: error: COPY failed for table "sites": ERROR:  bad "Ada"\nCONTEXT:  COPY sites, line 1: "Ada Lovelace"\n' >&2; exit 1; }
        exit 0 ;;
      *psql*) echo 1024 ;;
    esac ;;
  run)
    volume="$(printf '%s\\n' "$@" | sed -n 's|^\\(coresuite_[a-z]*\\):/data.*|\\1|p')"
    data="$dir/volumes/$volume"
    case "$args" in
      *"--entrypoint du"*) printf '10\\t/data\\n' ;;
      *"--entrypoint tar"*)
        fails "tar-$volume" && { printf 'half a tar'; exit 1; }
        tar -C "$data" -cf - .
        # A file that only shows up after the first copy.
        if [[ -d $dir/late/$volume ]]; then cp -r "$dir/late/$volume/." "$data"; fi ;;
      *"stat -c"*) echo 1654:1654 ;;
      *"cat deleted-companies.jsonl"*) if [[ -f $data/deleted-companies.jsonl ]]; then cat "$data/deleted-companies.jsonl"; fi ;;
      *"mv new.jsonl"*) mkdir -p "$data"; cat > "$data/deleted-companies.jsonl" ;;
      *"wc -l"*) find "$data" -type f | wc -l ;;
      *"find /data -mindepth"*) rm -rf "$data"; mkdir "$data"; tar -C "$data" -xf - ;;
      *"find . -type f"*) cd "$data" && find . -type f ;;
    esac ;;
  compose)
    case "$args" in
      *printenv*) value="$(sed -n "s/^\${@: -1}=//p" "$dir/api.env")"; [[ -n $value ]] && echo "$value" ;;
      *"compose stop"*)
        # A deletion that the application finished just before it was stopped.
        if [[ -f $dir/late-line ]]; then mkdir -p "$dir/volumes/coresuite_deletions"; cat "$dir/late-line" >> "$dir/volumes/coresuite_deletions/deleted-companies.jsonl"; fi ;;
      *"ps -q postgres"*) echo id-postgres ;;
      *"FROM pg_tables"*) cat "$dir/existing-tables" ;;
      *"SELECT count"*) table="\${args##* }"; sed -n "s/^$table //p" "$dir/row-counts" ;;
      *) exit 0 ;;
    esac ;;
esac
`;

// "Encrypts" by putting a line in front. Like the real one it refuses to decrypt with another key or a changed file.
const AGE = `#!/usr/bin/env bash
dir="$(cd "$(dirname "$0")" && pwd)"
echo "age $*" >> "$dir/calls.log"
if [[ $1 == -d ]]; then
  [[ "$(cat "$3")" == right-key ]] || { cat > /dev/null; echo "age: no identity matched" >&2; exit 1; }
  IFS= read -r header && [[ $header == encrypted ]] || { echo "age: bad header" >&2; exit 1; }
  cat
else
  [[ $1 == -R && -f $2 ]] || exit 2
  grep -qx age "$dir/fail.txt" && { head -c 5; cat > /dev/null; exit 1; }
  echo encrypted; cat
fi
`;

const CURL = `#!/usr/bin/env bash
dir="$(cd "$(dirname "$0")" && pwd)"
echo "curl $*" >> "$dir/calls.log"
{ cat "$2"; cat; } > "$dir/mail.txt"
! grep -qx curl "$dir/fail.txt"
`;

// Git Bash on Windows has no flock; on Linux (CI) the real one is used.
const FLOCK = '#!/usr/bin/env bash\nexit 0\n';

/** A folder with the fakes in bin/ and an empty backup folder; `run` starts a script with them on PATH. */
export function sandbox() {
  const root = mkdtempSync(join(tmpdir(), 'backup-test-'));
  const bin = join(root, 'bin');
  const backups = join(root, 'coresuite-backup');
  mkdirSync(bin);
  mkdirSync(backups);
  const write = (path, text) => {
    mkdirSync(dirname(join(root, path)), { recursive: true });
    writeFileSync(join(root, path), text);
  };
  const tools = { docker: DOCKER, age: AGE, curl: CURL, ...(process.platform === 'win32' ? { flock: FLOCK } : {}) };
  for (const [name, text] of Object.entries(tools)) {
    write(`bin/${name}`, text);
    chmodSync(join(bin, name), 0o755);
  }
  write('bin/fail.txt', '');
  write('bin/calls.log', '');
  return {
    root,
    backups,
    write,
    read: (path) => readFileSync(join(root, path), 'utf8'),
    exists: (path) => existsSync(join(root, path)),
    remove: (path) => rmSync(join(root, path), { recursive: true, force: true }),
    run: (script, args = [], env = {}) => {
      const r = spawnSync('bash', [scriptPath(script), ...args], {
        encoding: 'utf8',
        env: { ...process.env, PATH: `${bin}${delimiter}${process.env.PATH}`, BACKUP_DIR: bashPath(backups), ...env },
      });
      return { code: r.status, stdout: r.stdout, stderr: r.stderr, output: r.stdout + r.stderr };
    },
  };
}
