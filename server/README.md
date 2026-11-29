# BoardHawk Server

Your own sync server for BoardHawk. It keeps your boards the same on every PC you use, with an account for each
person, and a web panel to start, stop and watch it.

- **End-to-end encrypted.** Each PC encrypts your boards with a key made from your password before sending them.
  The server stores locked records and can't read your boards, cards, notes or attachments. Not even the person who
  runs the server can.
- **Optional.** BoardHawk works on its own with everything saved on the PC. Turning sync on doesn't move your boards
  off the PC: each one keeps a full copy and syncs when the server can be reached.
- **Small.** One program with a SQLite database. Runs on a Windows PC, a Linux box, a Raspberry Pi, a NAS or a VPS.

## Install

Pick one. All of them listen on port **8486** and keep their data in one folder you can back up.

### Windows

Click **Install** on BoardHawk Server under **Bytehawk Servers** in the Bytehawk Studio Launcher, or download
**BoardHawkServer-<version>-Setup.exe** from the
[latest server release](https://github.com/adamglassner/boardwalk/releases?q=server-v) and run it. It installs a
Windows service that starts with Windows, can open the firewall for your home network, and opens the web panel when
it's done.

Data: `C:\ProgramData\BoardHawk Server`.

### Docker

```sh
docker run -d --name boardhawk --restart unless-stopped \
  -p 8486:8486 -v boardhawk-data:/data \
  ghcr.io/adamglassner/boardhawk-server:latest
```

or with Compose, using [docker-compose.yml](docker-compose.yml): `docker compose up -d`. The image is built for
x64 and ARM64 and has a health check.

### Linux (standalone)

Download **BoardHawkServer-<version>-linux-x64.tar.gz** (or `linux-arm64` for a Raspberry Pi 4/5), unpack it and
run `sudo ./install.sh`. That installs it to `/opt/boardhawk-server` as a systemd service (data in
`/var/lib/boardhawk-server`). To try it without installing, run `./start-here.sh`.

### Windows without installing

Unzip **BoardHawkServer-<version>-win-x64.zip** and double-click `Start-BoardHawk-Server.cmd`. Data goes in the
`data` folder next to it. `Install-Service.ps1` turns it into a Windows service later.

## Uninstall

Uninstalling keeps the server's data (every account and everything synced) unless you choose to delete it, so a
reinstall picks up where it left off. Every PC always keeps its own copy of its boards.

- **Windows installer:** Start Menu → **Uninstall BoardHawk Server**, Settings → Apps, or **Uninstall** on BoardHawk
  Server in the Bytehawk Studio Launcher. It asks whether to delete the data too (default: keep it).
  Silent: `"C:\Program Files\BoardHawk Server\unins000.exe" /SILENT /DELETEDATA=1` (leave out `/DELETEDATA=1`
  to keep the data).
- **Docker:** `docker rm -f boardhawk`, then `docker volume rm boardhawk-data` to delete the data
  (with Compose: `docker compose down`, and delete the `boardhawk-data` folder).
- **Linux:** `sudo boardhawk-server-uninstall`; add `--delete-data` to remove `/var/lib/boardhawk-server` too.
- **Windows without installing:** close it (or run `Uninstall-Service.ps1` if you made it a service; add
  `-DeleteData` to remove the data), then delete the folder.

## First run

Open `http://<server>:8486` in a browser. The first visit asks you to create the **admin** account for the web
panel (this is separate from the BoardHawk accounts people sync with).

Then, from the panel:

1. **Invites** → create an invite code for each person, or turn on **Open sign-up** in **Settings**.
2. On each PC: BoardHawk → **Sync & Devices** in the sidebar → enter the server address, choose **Create an
   account** on the first PC (and save the recovery key it shows) and **Sign in** on the others.

The panel's **Overview** shows the address to type in BoardHawk, whether syncing is running, requests over the
last hour, users, devices and recent activity. **Stop** pauses syncing (PCs keep their boards and catch up later),
**Restart** restarts the server. **Users** lets you turn accounts off, sign out their devices, or erase what's
synced. **Logs** has the activity log and the server's own log. **Settings → Backup** downloads a copy of the
database.

## Reaching it from outside your home

The apps talk plain HTTP on your home network. To sync from anywhere, put the server behind HTTPS: a reverse proxy
(Caddy, nginx, Traefik), a tunnel (Tailscale, Cloudflare Tunnel), or built-in HTTPS with your own certificate:

| Setting | Environment variable | Default |
| --- | --- | --- |
| Port | `BH_PORT` | `8486` |
| Data folder | `BH_DATA` | `data` next to the program (`/data` in Docker) |
| HTTPS port | `BH_HTTPS_PORT` | off |
| HTTPS certificate (.pfx) | `BH_HTTPS_CERT`, `BH_HTTPS_CERT_PASSWORD` | |
| First admin, without the setup page | `BH_ADMIN_USERNAME`, `BH_ADMIN_PASSWORD` | |

The same settings can go in `appsettings.json` under `"BoardHawk"` (`Port`, `DataFolder`, `HttpsPort`,
`HttpsCertificate`, `HttpsCertificatePassword`).

## Forgotten passwords

- **A BoardHawk account:** use **Forgot your password?** in the app with the recovery key saved when the account
  was made. The server can't reset it: without the password or the recovery key, the data can't be unlocked. The
  admin can still erase the account's synced data so it can start over from a device that has it.
- **The web panel admin:** stop the server, start it once with `BH_ADMIN_USERNAME` and `BH_ADMIN_PASSWORD` set to a
  new admin, and sign in with that.

## How it works

See [PROTOCOL.md](PROTOCOL.md) for the API and the encryption. In short: each board (its columns, cards, labels and
templates) is sealed with AES-256-GCM on the PC and sent as one record with a timestamp, and card attachments are
sealed the same way and stored as files. The server gives each change a sequence number; PCs send what changed and
fetch everything after the last number they saw. When two PCs change the same board, the newest change wins. Deletes
are kept as markers so every PC sees them.

## Building

```sh
dotnet test server/BoardHawk.Server.Tests
dotnet run --project server/BoardHawk.Server         # http://localhost:8486
docker build -f server/Dockerfile -t boardhawk-server .
```

The [Server workflow](../.github/workflows/server.yml) tests it, builds the standalone packages, the Docker image
and the Windows installer, takes screenshots of the web panel against a server with demo data, and publishes a
`server-v<version>` release (never marked "latest", so the launcher keeps installing the app) when the version in
`BoardHawk.Server.csproj` changes on `main`.
