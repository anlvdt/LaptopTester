#!/usr/bin/env node
import { copyFileSync, cpSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { join, resolve } from "node:path";
import { spawnSync } from "node:child_process";

const ROOT = resolve(new URL("..", import.meta.url).pathname);
loadLocalEnv();

const ACCOUNT_HOME = "/home/vxpqghqxhosting";
const APP_ROOT = `${ACCOUNT_HOME}/public_html/app.laptoptester.io.vn`;
const ACCOUNT_TMP = `${ACCOUNT_HOME}/tmp`;
const BACKUP_DIR = `${ACCOUNT_HOME}/backups`;
const rawArgs = process.argv.slice(2);
const args = new Set(rawArgs);
const shouldDeploy = args.has("--deploy");
const backupOnly = args.has("--backup-only");
const listBackups = args.has("--list-backups");
const restoreTarget = readArgValue("--restore") || (args.has("--restore-latest") ? "latest" : "");

function readArgValue(flag) {
  const index = rawArgs.indexOf(flag);
  if (index === -1) return "";
  const value = rawArgs[index + 1]?.trim();
  return value && !value.startsWith("--") ? value : "";
}

function loadLocalEnv() {
  const envPath = join(ROOT, ".env.local");
  if (!existsSync(envPath)) return;

  for (const line of readFileSync(envPath, "utf8").split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith("#")) continue;

    const separator = trimmed.indexOf("=");
    if (separator === -1) continue;

    const key = trimmed.slice(0, separator).trim();
    let value = trimmed.slice(separator + 1).trim();
    if (!key || process.env[key] !== undefined) continue;

    if (
      (value.startsWith('"') && value.endsWith('"')) ||
      (value.startsWith("'") && value.endsWith("'"))
    ) {
      value = value.slice(1, -1);
    }

    process.env[key] = value;
  }
}

function run(command, commandArgs, options = {}) {
  const result = spawnSync(command, commandArgs, {
    cwd: ROOT,
    stdio: "inherit",
    shell: false,
    ...options,
  });
  if (result.status !== 0) {
    process.exit(result.status ?? 1);
  }
}

function read(command, commandArgs) {
  const result = spawnSync(command, commandArgs, {
    cwd: ROOT,
    encoding: "utf8",
    shell: false,
  });
  if (result.status !== 0) return "";
  return result.stdout.trim();
}

function sshArgs() {
  const values = [];
  const port = process.env.INET_SSH_PORT?.trim();
  const identityFile = process.env.INET_SSH_IDENTITY_FILE?.trim();

  if (port) {
    if (!/^\d{1,5}$/.test(port)) {
      console.error("INET_SSH_PORT must be numeric.");
      process.exit(1);
    }
    values.push("-p", port);
  }

  if (identityFile) {
    values.push("-i", identityFile);
  }

  return values;
}

function scpArgs() {
  const values = [];
  const port = process.env.INET_SSH_PORT?.trim();
  const identityFile = process.env.INET_SSH_IDENTITY_FILE?.trim();

  if (port) {
    if (!/^\d{1,5}$/.test(port)) {
      console.error("INET_SSH_PORT must be numeric.");
      process.exit(1);
    }
    values.push("-P", port);
  }
  if (identityFile) values.push("-i", identityFile);

  return values;
}

const sha = read("git", ["rev-parse", "--short", "HEAD"]) || "local";
const dirty = Boolean(read("git", ["status", "--porcelain"]));
const stamp = new Date().toISOString().replace(/[-:]/g, "").replace(/\..+/, "Z");
const releaseName = `laptoptester-web-${sha}${dirty ? "-dirty" : ""}-${stamp}`;
const releaseDir = join(ROOT, "deploy", "releases");
const zipPath = join(releaseDir, `${releaseName}.zip`);
const commandsPath = join(releaseDir, `${releaseName}.commands.txt`);
const manifestPath = join(releaseDir, `${releaseName}.manifest.json`);
const standalone = join(ROOT, ".next", "standalone");

function remoteExecCommands(commands, label) {
  const commandText = `${commands.join("\n")}\n`;
  const commandFileName = `${label}-${releaseName}.commands.txt`;
  const commandFilePath = join(releaseDir, commandFileName);

  mkdirSync(releaseDir, { recursive: true });
  writeFileSync(commandFilePath, commandText);

  console.log(`\nSaved ${label} commands:\n${commandFilePath}\n`);
  console.log("Run on cPanel Terminal:");
  console.log("-----");
  console.log(commandText.trimEnd());
  console.log("-----\n");

  if (shouldDeploy) {
    const sshTarget = process.env.INET_SSH_TARGET?.trim();
    if (!sshTarget) {
      console.error("Missing INET_SSH_TARGET. Set it to your cPanel SSH target, for example user@example.com.");
      process.exit(1);
    }
    console.log(`Running ${label} commands on ${sshTarget} ...`);
    run("ssh", [...sshArgs(), sshTarget, "bash", "-s"], {
      input: commandText,
      stdio: ["pipe", "inherit", "inherit"],
    });
    console.log(`\nRemote ${label} completed.`);
  }
}

function backupCommands(reason = "manual") {
  const safeReason = reason.replace(/[^a-z0-9-]/gi, "-").toLowerCase() || "manual";
  return [
    `APP=${APP_ROOT}`,
    `BACKUP_DIR=${BACKUP_DIR}`,
    `BACKUP="$BACKUP_DIR/laptopia-${safeReason}-$(date +%Y%m%d%H%M%S).tar.gz"`,
    "mkdir -p \"$BACKUP_DIR\"",
    "test -d \"$APP\"",
    "tar -czf \"$BACKUP\" -C \"$APP\" .",
    "ls -lh \"$BACKUP\"",
  ];
}

function restoreCommands(target) {
  const targetIsLatest = target === "latest";
  if (!targetIsLatest && !target.startsWith(`${BACKUP_DIR}/`)) {
    console.error(`Restore target must be "latest" or a backup under ${BACKUP_DIR}.`);
    process.exit(1);
  }
  if (!targetIsLatest && !target.endsWith(".tar.gz")) {
    console.error("Restore target must be a .tar.gz backup.");
    process.exit(1);
  }

  return [
    `APP=${APP_ROOT}`,
    `BACKUP_DIR=${BACKUP_DIR}`,
    `RESTORE_TMP=${ACCOUNT_TMP}/laptopia-restore-$(date +%Y%m%d%H%M%S)`,
    targetIsLatest
      ? 'BACKUP="$(ls -1t "$BACKUP_DIR"/laptopia-*.tar.gz 2>/dev/null | sed -n \'1p\')"'
      : `BACKUP=${target}`,
    'test -n "$BACKUP"',
    'test -f "$BACKUP"',
    "mkdir -p \"$BACKUP_DIR\" \"$RESTORE_TMP\"",
    `tar -czf "$BACKUP_DIR/laptopia-pre-restore-$(date +%Y%m%d%H%M%S).tar.gz" -C "$APP" .`,
    "tar -xzf \"$BACKUP\" -C \"$RESTORE_TMP\"",
    'test -f "$RESTORE_TMP/server.js"',
    'test -d "$RESTORE_TMP/.next"',
    'find "$APP" -mindepth 1 -maxdepth 1 ! -name tmp -exec rm -rf {} +',
    "cp -a \"$RESTORE_TMP/.\" \"$APP/\"",
    "mkdir -p \"$APP/tmp\"",
    "touch \"$APP/tmp/restart.txt\"",
    "echo \"Restored $BACKUP\"",
    "ls -lah \"$APP\" | sed -n '1,40p'",
  ];
}

if (listBackups) {
  remoteExecCommands([
    `BACKUP_DIR=${BACKUP_DIR}`,
    "mkdir -p \"$BACKUP_DIR\"",
    'ls -1t "$BACKUP_DIR"/laptopia-*.tar.gz 2>/dev/null | sed -n "1,20p"',
  ], "list-backups");
  process.exit(0);
}

if (backupOnly) {
  remoteExecCommands(backupCommands("manual"), "backup");
  process.exit(0);
}

if (restoreTarget) {
  remoteExecCommands(restoreCommands(restoreTarget), "restore");
  process.exit(0);
}

if (!args.has("--skip-build")) {
  // Bake git identity into /api/health (and any NEXT_PUBLIC_* consumers).
  // Short SHA matches release zip naming: laptopia-io-vn-<sha>[-dirty]-...
  const buildId = dirty ? `${sha}-dirty` : sha;
  const buildEnv = {
    ...process.env,
    NEXT_PUBLIC_BUILD_ID: process.env.NEXT_PUBLIC_BUILD_ID || buildId,
    BUILD_ID: process.env.BUILD_ID || buildId,
  };
  console.log(`Building with BUILD_ID=${buildEnv.NEXT_PUBLIC_BUILD_ID}`);
  run("npm", ["run", "build"], { env: buildEnv });
}

if (!existsSync(standalone)) {
  console.error("Missing .next/standalone. Run npm run build first.");
  process.exit(1);
}

mkdirSync(join(standalone, ".next", "static"), { recursive: true });
mkdirSync(join(standalone, "public"), { recursive: true });
cpSync(join(ROOT, ".next", "static"), join(standalone, ".next", "static"), { recursive: true });
cpSync(join(ROOT, "public"), join(standalone, "public"), { recursive: true });
copyFileSync(join(ROOT, "package.json"), join(standalone, "package.json"));

mkdirSync(releaseDir, { recursive: true });
rmSync(zipPath, { force: true });
run("zip", ["-qr", zipPath, "."], { cwd: standalone });

const remoteZip = `${ACCOUNT_TMP}/${releaseName}.zip`;
const remoteNew = `${ACCOUNT_TMP}/${releaseName}`;
const remoteBackup = `${BACKUP_DIR}/laptopia-deploy-$(date +%Y%m%d%H%M%S).tar.gz`;

const remoteCommands = [
  `APP=${APP_ROOT}`,
  `ZIP=${remoteZip}`,
  `NEW=${remoteNew}`,
  `BACKUP_DIR=${BACKUP_DIR}`,
  `BACKUP=${remoteBackup}`,
  `mkdir -p ${ACCOUNT_TMP} "$BACKUP_DIR"`,
  "rm -rf \"$NEW\"",
  "mkdir -p \"$NEW\"",
  "unzip -q \"$ZIP\" -d \"$NEW\"",
  "tar -czf \"$BACKUP\" -C \"$APP\" .",
  "rm -rf \"$APP/.next\" \"$APP/node_modules\" \"$APP/public\" \"$APP/package.json\" \"$APP/server.js\"",
  "cp -a \"$NEW/.\" \"$APP/\"",
  "mkdir -p \"$APP/tmp\"",
  "touch \"$APP/tmp/restart.txt\"",
  "echo \"Backup saved: $BACKUP\"",
  "ls -lah \"$APP\" | sed -n '1,40p'",
].join("\n");

const manifest = {
  releaseName,
  commit: sha,
  dirty,
  buildId: dirty ? `${sha}-dirty` : sha,
  createdAt: new Date().toISOString(),
  domain: "https://app.laptoptester.io.vn",
  appRoot: APP_ROOT,
  localZip: zipPath,
  remoteZip,
  remoteNew,
  remoteBackup,
  verifyUrls: [
    "https://app.laptoptester.io.vn/vi",
    "https://app.laptoptester.io.vn/vi/test/quick",
    "https://app.laptoptester.io.vn/api/health",
  ],
};

writeFileSync(commandsPath, `${remoteCommands}\n`);
writeFileSync(manifestPath, `${JSON.stringify(manifest, null, 2)}\n`);

console.log(`\nCreated release bundle:\n${zipPath}\n`);
console.log(`Saved cPanel commands:\n${commandsPath}\n`);
console.log(`Saved release manifest:\n${manifestPath}\n`);
if (dirty) {
  console.log("Warning: the working tree has uncommitted changes. Commit before publishing if you need an exact release reference.\n");
}
console.log("Upload this file to cPanel Terminal/File Manager as:");
console.log(remoteZip);
console.log("\nThen run on cPanel Terminal:");
console.log("-----");
console.log(remoteCommands);
console.log("-----\n");

if (shouldDeploy) {
  const sshTarget = process.env.INET_SSH_TARGET?.trim();
  if (!sshTarget) {
    console.error("Missing INET_SSH_TARGET. Set it to your cPanel SSH target, for example user@example.com.");
    process.exit(1);
  }

  console.log(`Uploading release to ${sshTarget}:${remoteZip} ...`);
  run("scp", [...scpArgs(), zipPath, `${sshTarget}:${remoteZip}`]);

  console.log("Running remote publish commands ...");
  run("ssh", [...sshArgs(), sshTarget, "bash", "-s"], {
    input: `${remoteCommands}\n`,
    stdio: ["pipe", "inherit", "inherit"],
  });

  console.log("\nRemote publish completed. Verify:");
  for (const url of manifest.verifyUrls) {
    console.log(`curl -I ${url}`);
  }
}
