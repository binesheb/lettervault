# Automated deployment to jsplserver

## Deployment behaviour

The GitHub Actions workflow runs the .NET build and the SQL Server + web-container smoke test first. A deployment job is considered only for a push to `main` after those checks pass. It is disabled by default.

For pushes to `main`, GitHub Actions publishes an immutable Docker image tagged with the commit SHA to GitHub Container Registry (GHCR). When deployment is enabled, GitHub Actions connects to jsplserver over SSH and asks `deploy.sh` to deploy that exact image. The script:
1. Serializes deployments with a lock.
2. Requires a clean server checkout and an existing private `.env`.
3. Fetches `origin/main` and refuses a commit that is not the current main revision.
4. Builds the new web image and replaces only the `lettervault` web container.
5. Waits up to 180 seconds for the login endpoint.
6. If deployment fails, resets the application source to the previous commit and attempts to rebuild/restart the previous web version.

The SQL Server container is not deliberately restarted by the deployment command. Named volumes for SQL data, PDFs and the company logo are not removed. The deployment script never runs `docker compose down -v`.

## One-time server setup

1. Install LetterVault normally using the interactive installer. This creates the private `.env` and named Docker volumes.
2. Keep the Git checkout in a stable path, for example `/opt/lettervault`. The SSH deployment account must own the checkout and have permission to run Docker Compose.
3. Confirm the checkout's remote is `https://github.com/binesheb/lettervault.git`, the checked-out branch is `main`, and `git status --short` is empty. Do not store `.env` in Git.
4. Confirm these commands work as the SSH deployment account:
   ```bash
   cd /opt/lettervault
   docker compose ps
   bash -n deploy.sh
   ```
5. Keep a tested backup of the SQL database, PDF volume and branding volume before enabling automatic deployment. A code rollback does not roll back database changes or user data.\n6. After the first successful image publication, open the repository's **Packages** section, open the `lettervault` container package, and set its visibility to **Public** so jsplserver can pull it without storing a registry password. Do not publish secrets or runtime data in the image.

## Configure GitHub access

Create a dedicated SSH key pair on a trusted administrator workstation (do not commit either key):

```bash
ssh-keygen -t ed25519 -C "github-actions-lettervault-deploy" -f lettervault_github_deploy
```

Append the contents of `lettervault_github_deploy.pub` to the deployment account's `~/.ssh/authorized_keys` on jsplserver. Keep the private key file secret. Verify the server SSH host-key fingerprint through a trusted channel before accepting it. Capture the verified known-hosts entry for the server (including the SSH port if non-standard).

In the GitHub repository, add these **Actions secrets**:

| Secret | Value |
|---|---|
| `DEPLOY_HOST` | jsplserver's reachable IP address or DNS name |
| `DEPLOY_USER` | SSH deployment account |
| `DEPLOY_SSH_KEY` | Entire private key from `lettervault_github_deploy` |
| `DEPLOY_KNOWN_HOSTS` | Verified SSH host-key line(s), not an unverified scan |

Add these **Actions variables**:

| Variable | Value |
|---|---|
| `LETTERVAULT_AUTO_DEPLOY` | `true` to enable; leave unset or set to `false` to disable |
| `DEPLOY_PATH` | Absolute checkout path, e.g. `/opt/lettervault` |

The workflow uses the GitHub Actions `production` environment. Configure environment protection/approvals there if you want a manual approval before each production deployment.

## Operating model

- Pull requests: build and container smoke test only; never deploy.
- Push/merge to `main`: build and smoke test, then deploy automatically only when `LETTERVAULT_AUTO_DEPLOY=true`.
- Failed CI: deployment job does not run.
- Failed application health check: the script attempts an application-code rollback and fails the workflow.
- Manual recovery: SSH to the server, inspect `docker compose ps` and `docker compose logs --tail=200 lettervault`. To redeploy the current main revision, run `bash /opt/lettervault/deploy.sh "$(git -C /opt/lettervault rev-parse origin/main)"` from a trusted shell after fetching `origin/main`.

## Important safeguards and limits

- This is an application deployment mechanism, not a backup system. Keep independent, tested backups.
- The rollback restores the previous application image when the previous image is available locally; it does not reverse SQL schema changes, data changes, or generated documents.\n- GHCR package visibility must be Public for the documented password-free server pull. If the package is kept private, configure a dedicated read-only GHCR credential on the server before enabling deployment.
- Do not edit tracked application files directly on the server. Make changes in GitHub and merge them to `main`.
- The deployment SSH account has Docker control permissions; protect its private key and GitHub secrets accordingly.
- The app is not production-ready solely because auto-deployment works. Resolve the SQL Server production licensing, EF Core migration strategy, HTTPS, security review and backup/restore testing before staff rollout.
- This deployment does not change Mailcow, MikroTik, host firewall rules or reverse-proxy configuration.
