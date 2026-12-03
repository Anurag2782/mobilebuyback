# Backup and restore guide
## What is backed up
`scripts/backup.sh` makes (1) a compressed PostgreSQL dump `db-DATE.sql.gz` and (2) the customer photos `uploads-DATE.tar.gz` into `BACKUP_DIR` (default `~/backups`), checks both files are readable, and deletes backups older than `BACKUP_KEEP_DAYS` (14). It is safe to run while the site is live. Keep `.env` safe separately (password manager): it holds the secrets.
**Backups contain customer names, phone numbers, addresses and photos: protect them like the database.** Files are created readable only by you (mode 600).

## Automatic daily backup
`crontab -e` → `0 2 * * * /home/deploy/MobileBuyback/scripts/backup.sh >> /home/deploy/backup.log 2>&1`
Check `tail ~/backup.log` and `ls -lh ~/backups` weekly.

## Off-server copy (required: a backup on the same server is lost if the server is lost)
Easiest: install `rclone` (`sudo apt install rclone`), run `rclone config` once to link a cloud storage account owned by the client (or a second server over SFTP), then set `RCLONE_REMOTE=myremote:mbb-backups` in `.env`. `backup.sh` then copies each new backup off the server. For sensitive data use an rclone *crypt* remote so the copy is encrypted. Also enable the VPS provider's snapshot feature as an extra layer.

## Verify a backup (monthly, without touching the live site)
`./scripts/verify-backup.sh ~/backups/db-YYYYMMDD-HHMMSS.sql.gz` loads it into a temporary database and prints row counts (requests, snapshots, variants, admins, rules). A backup that was never verified is not a backup.

## Restore (replaces the live data; the site is briefly offline)
1. Pick the backup files (`ls -lt ~/backups`).
2. `./scripts/restore.sh ~/backups/db-….sql.gz ~/backups/uploads-….tar.gz` and type `RESTORE`. It first takes a safety backup of the current state, stops the API, recreates the database, loads the dump, restores the photos, starts the API.
3. Check: it prints the number of restored requests; run `./scripts/smoke-test.sh`; open the admin dashboard and one old request with a photo.

## New server (disaster recovery)
Repeat the Deployment guide steps 1-6 on a new VPS (same `.env`), start with `./scripts/init-letsencrypt.sh`, then `./scripts/restore.sh` with the latest off-server backup. Point the domain's A record to the new IP.
