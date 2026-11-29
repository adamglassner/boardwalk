#!/usr/bin/env bash
# Installs BoardHawk Server as a systemd service:  sudo ./install.sh
# Program: /opt/boardhawk-server   Data: /var/lib/boardhawk-server   Port: 8486
set -euo pipefail
if [ "$(id -u)" -ne 0 ]; then echo "Run this with sudo: sudo ./install.sh"; exit 1; fi
here="$(cd "$(dirname "$0")" && pwd)"

id boardhawk >/dev/null 2>&1 || useradd --system --home /var/lib/boardhawk-server --shell /usr/sbin/nologin boardhawk
mkdir -p /opt/boardhawk-server /var/lib/boardhawk-server
systemctl stop boardhawk-server 2>/dev/null || true
cp -r "$here/BoardHawkServer" "$here/wwwroot" /opt/boardhawk-server/
[ -f /opt/boardhawk-server/appsettings.json ] || cp "$here/appsettings.json" /opt/boardhawk-server/
chmod +x /opt/boardhawk-server/BoardHawkServer
chown -R boardhawk:boardhawk /var/lib/boardhawk-server
cp "$here/boardhawk-server.service" /etc/systemd/system/
install -m 755 "$here/uninstall.sh" /usr/local/sbin/boardhawk-server-uninstall
systemctl daemon-reload
systemctl enable --now boardhawk-server

ip=$(hostname -I 2>/dev/null | awk '{print $1}')
echo
echo "BoardHawk Server is running."
echo "  Web panel:  http://${ip:-localhost}:8486"
echo "  Status:     systemctl status boardhawk-server"
echo "  Logs:       journalctl -u boardhawk-server -f"
echo "  Uninstall:  sudo boardhawk-server-uninstall   (add --delete-data to remove the data too)"
echo "If a firewall is on, allow port 8486 (for example: sudo ufw allow 8486/tcp)."
