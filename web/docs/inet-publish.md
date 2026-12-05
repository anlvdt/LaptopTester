# iNET Publish Runbook

Laptopia runs on iNET/cPanel as a Next.js standalone Node app.

- Domain: `https://laptopia.io.vn`
- iNET hosting service: `qftxqjtd.000web.xyz`
- cPanel URL: `https://turboweb-022607.000nethost.com:2083/`
- Hosting IP: `103.75.187.26`
- FTP port: `21`
- cPanel/FTP user: `vxpqghqxhosting`
- App root: `/home/vxpqghqxhosting/public_html/laptopia.io.vn`
- Account home: `/home/vxpqghqxhosting`
- Backup directory: `/home/vxpqghqxhosting/backups`
- Startup file: `server.js`
- Runtime: Node.js production app in cPanel

## Fast Publish

1. Build and package locally:

   ```bash
   npm run publish:inet
   ```

2. Upload the generated ZIP from `deploy/releases/` to `/home/vxpqghqxhosting/tmp/` on cPanel.

3. Paste the remote commands printed by the script into cPanel Terminal. The same commands
   are also saved next to the ZIP as `*.commands.txt`; release metadata is saved as
   `*.manifest.json`.

The remote commands create a timestamped backup under `/home/vxpqghqxhosting/backups/`, replace only the standalone app files, and touch `tmp/restart.txt` to restart the Node app.

## Backup And Restore

Create a manual backup command file without building a new release:

```bash
npm run backup:inet
```

List the latest backup archives:

```bash
npm run list-backups:inet
```

Restore the latest backup command file:

```bash
npm run restore:inet -- latest
```

Restore a specific backup command file:

```bash
npm run restore:inet -- /home/vxpqghqxhosting/backups/laptopia-deploy-YYYYMMDDHHMMSS.tar.gz
```

For each command above, paste the generated commands into cPanel Terminal unless SSH publish is configured. Restore commands first create a `laptopia-pre-restore-*.tar.gz` backup of the current app, extract the selected backup into a temporary directory, verify `server.js` and `.next/`, replace the app files, and touch `tmp/restart.txt`.

## SSH Publish

If cPanel SSH is enabled, set these variables in your local shell or `.env.local`:

```bash
INET_SSH_TARGET=vxpqghqxhosting@example.com
INET_SSH_PORT=22
INET_SSH_IDENTITY_FILE=/absolute/path/to/private-key
```

Then build, upload, deploy, backup, and restart in one command:

```bash
npm run publish:inet -- --deploy
```

Backup, list, and restore can also run over SSH:

```bash
npm run backup:inet -- --deploy
npm run list-backups:inet -- --deploy
npm run restore:inet -- latest --deploy
```

`INET_SSH_TARGET` is required for `--deploy`; `INET_SSH_PORT` and
`INET_SSH_IDENTITY_FILE` are optional. Keep SSH keys and passwords out of git.

## Verify

After publish, verify at least:

```bash
curl -sS -o /dev/null -w "%{http_code}\n" https://laptopia.io.vn/vi
curl -sS -o /dev/null -w "%{http_code}\n" 'https://laptopia.io.vn/vi/tools/handover?role=buyer'
curl -sS https://laptopia.io.vn/ads.txt
curl -sS https://laptopia.io.vn/api/health
```

`npm run publish:inet` bakes `NEXT_PUBLIC_BUILD_ID` / `BUILD_ID` from
`git rev-parse --short HEAD` (suffix `-dirty` if the tree is dirty) into the
standalone build. After deploy, `/api/health` must report that same id:

```bash
# Local expected id (clean tree)
git rev-parse --short HEAD

# Live must match
curl -sS https://laptopia.io.vn/api/health | jq -r .buildId
```

If `buildId` is `"dev"`, the live release was built without that env (older
pipeline). Rebuild/publish once to pin the commit for 100% verification.

Use cPanel Setup Node.js App to restart manually only if `tmp/restart.txt` does not reload the app.
