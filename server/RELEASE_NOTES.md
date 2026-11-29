Your own sync server for BoardHawk: keeps your boards the same on every PC, with an account for each person and a web panel to run it. Boards are end-to-end encrypted: each PC locks them with your password before sending, so the server can't read them. See [server/README.md](https://github.com/adamglassner/boardwalk/blob/main/server/README.md) for setup, or install it from **Bytehawk Servers** in the Bytehawk Studio Launcher.

## Downloads

- **BoardHawkServer-<version>-Setup.exe**: Windows installer. Installs a Windows service, can open the firewall for your home network, and opens the web panel.
- **BoardHawkServer-<version>-win-x64.zip**: Windows without installing. Run `Start-BoardHawk-Server.cmd`.
- **BoardHawkServer-<version>-linux-x64.tar.gz** / **linux-arm64.tar.gz**: Linux and Raspberry Pi. `sudo ./install.sh` sets up a systemd service.
- **Docker:** `docker run -d -p 8486:8486 -v boardhawk-data:/data ghcr.io/adamglassner/boardhawk-server`

## 1.0.0

- First release, for BoardHawk 1.2.0 and later: accounts with invite codes or open sign-up, end-to-end encrypted sync of boards and card attachments, recovery keys, and a web panel (overview, users, invites, settings, logs, backup, stop and restart) in light and dark.
