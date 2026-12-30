# \# Backup and Restore Guide

# 

# \## 1. What is backed up

# 

# `scripts/backup.sh` creates two backup files inside `BACKUP\_DIR`:

# 

# 1\. \*\*Database:\*\* `db-DATE.sql.gz` — compressed PostgreSQL database dump.

# 2\. \*\*Customer photos:\*\* `uploads-DATE.tar.gz` — compressed archive of uploaded photos.

# 

# Configuration:

# 

# \- `BACKUP\_DIR`: backup directory (default: `\~/backups`).

# \- `BACKUP\_KEEP\_DAYS`: number of days to retain backups (default: `14`).

# \- `RCLONE\_REMOTE`: optional remote destination for off-server copies.

# 

# The script validates the compressed database and photo archive before publishing the backup files. It removes old local backup files after successful processing.

# 

# Backups can be taken while the website is running.

# 

# \*\*Important security notice:\*\* Backups contain customer names, phone numbers, addresses and photos. Protect them like production data. Backup files are created with restrictive permissions (mode `600`), and the backup directory is restricted to the server user (mode `700`).

# 

# Keep the `.env` file safe separately in the client's password manager. It contains database credentials, signing keys and other application secrets.

# 

# \## 2. Automatic daily backup

# 

# On the server, open the current user's cron configuration:

# 

# ```bash

# crontab -e

# ```

# 

# Add the following entries:

# 

# ```cron

# CRON\_TZ=Asia/Kolkata

# 30 2 \* \* \* /bin/bash /opt/recellhub/scripts/backup.sh >> /home/ubuntu/backups/backup.log 2>\&1

# ```

# 

# Adjust the paths and username for your server. For example, if the project is installed under `/home/deploy/MobileBuyback`, use that project's actual script path and a log path writable by the `deploy` user.

# 

# The example above runs every day at 2:30 AM India time.

# 

# Check backups periodically:

# 

# ```bash

# tail -n 50 \~/backups/backup.log

# ls -lh \~/backups

# ```

# 

# Also check available disk space:

# 

# ```bash

# df -h

# ```

# 

# \## 3. Optional off-server backup

# 

# A backup stored only on the application server can be lost if that server or its storage fails.

# 

# You can configure an optional off-server copy using `rclone`.

# 

# Install it:

# 

# ```bash

# sudo apt update

# sudo apt install -y rclone

# ```

# 

# Configure a remote:

# 

# ```bash

# rclone config

# ```

# 

# Use a cloud storage account owned by the client, or a second server accessible through SFTP.

# 

# Set the destination in `.env`:

# 

# ```dotenv

# RCLONE\_REMOTE=myremote:mbb-backups

# ```

# 

# Replace the example destination with the remote configured in `rclone`.

# 

# When `RCLONE\_REMOTE` is configured, `backup.sh` uploads both backup files after creating and validating them.

# 

# When it is not configured, the script keeps local backups and prints a warning. Off-server backup is optional in the current implementation.

# 

# For sensitive customer data, consider an encrypted `rclone crypt` remote and restrict access to the backup destination. Test that you can retrieve and decrypt the files.

# 

# Provider snapshots can also provide an additional recovery option, but should not replace database and photo backups.

# 

# \## 4. Verify a database backup

# 

# Verify backups periodically, preferably monthly.

# 

# This process restores the database dump into a temporary database. It does not replace or modify the live application database.

# 

# Run:

# 

# ```bash

# ./scripts/verify-backup.sh \~/backups/db-YYYYMMDD-HHMMSS.sql.gz

# ```

# 

# Replace the example filename with an actual backup file.

# 

# The script:

# 

# 1\. Checks the compressed database file.

# 2\. Creates a temporary verification database.

# 3\. Loads the backup into that database.

# 4\. Prints row counts for important tables.

# 5\. Removes the temporary database.

# 

# A backup that has never been tested is not a reliable recovery plan.

# 

# \## 5. Restore a backup

# 

# \*\*Warning: Restore is destructive.\*\* It replaces the live database and, when a photo archive is supplied, replaces the existing uploaded photos. The website may be unavailable during restoration.

# 

# Before proceeding:

# 

# \- Confirm that the selected database backup is correct.

# \- Confirm that the photo archive belongs to the same backup period.

# \- Ensure the server has enough free disk space.

# \- Ensure the database service is running.

# 

# List available backups:

# 

# ```bash

# ls -lt \~/backups

# ```

# 

# Run the restore command with both files:

# 

# ```bash

# ./scripts/restore.sh \\

# &#x20; \~/backups/db-YYYYMMDD-HHMMSS.sql.gz \\

# &#x20; \~/backups/uploads-YYYYMMDD-HHMMSS.tar.gz

# ```

# 

# The script asks you to type `RESTORE` before continuing.

# 

# \### What the restore script does

# 

# 1\. Validates the compressed database backup.

# 2\. Tests the database backup using a temporary database.

# 3\. Validates the photo archive paths when a photo archive is supplied.

# 4\. Requests explicit confirmation.

# 5\. Takes a mandatory safety backup of the current state.

# 6\. Stops the API.

# 7\. Recreates the application database.

# 8\. Loads the selected database backup.

# 9\. Restores uploaded photos if a photo archive was supplied.

# 10\. Starts the API and waits for its health check.

# 11\. Prints a restored-data count.

# 

# If you omit the photo archive, the existing uploaded photos are left unchanged:

# 

# ```bash

# ./scripts/restore.sh \~/backups/db-YYYYMMDD-HHMMSS.sql.gz

# ```

# 

# \*\*Important:\*\* If restoration fails after the database has been recreated, the API may remain stopped. Investigate the error and recover from the safety backup before reopening the website.

# 

# After a successful restore:

# 

# ```bash

# ./scripts/smoke-test.sh

# ```

# 

# Then manually verify:

# 

# \- Admin login works.

# \- The admin dashboard loads.

# \- Existing customer requests are visible.

# \- Photos open correctly.

# \- Customer-facing pages and API endpoints work.

# 

# \## 6. New server / disaster recovery

# 

# If the original server is lost or unusable:

# 

# 1\. Provision a new Ubuntu server.

# 2\. Install Docker and Docker Compose.

# 3\. Deploy the same application version and configuration.

# 4\. Restore the original `.env` securely.

# 5\. Configure the same database credentials and application secrets.

# 6\. Ensure the database service is running:

# 

# &#x20;  ```bash

# &#x20;  docker compose -f docker-compose.prod.yml --env-file .env up -d db

# &#x20;  ```

# 

# 7\. Copy the database and photo backups onto the new server.

# 8\. Run `scripts/restore.sh` with the selected backup files.

# 9\. Verify the API, website, admin dashboard and customer photos.

# 10\. Configure HTTPS after the domain points to the new server.

# 11\. Update the domain's DNS A record to the new server IP.

# 12\. Configure and verify scheduled backups again.

# 

# Use a consistent Docker Compose project name and volume configuration so the restore script operates on the intended application volumes.

# 

# Do not delete the old server's backups until the new server has been verified.

# 

# \## 7. Recovery checklist

# 

# \- \[ ] Database backup exists.

# \- \[ ] Photo backup exists.

# \- \[ ] Backup files pass validation.

# \- \[ ] Database backup has been restored successfully in a temporary database.

# \- \[ ] `.env` secrets are available securely.

# \- \[ ] Docker volumes and application configuration are correct.

# \- \[ ] API health check passes.

# \- \[ ] Website smoke tests pass.

# \- \[ ] Admin login and customer records are verified.

# \- \[ ] Customer photos are verified.

# \- \[ ] Scheduled backups are configured.

# \- \[ ] Optional off-server backup is configured and tested, if required.

