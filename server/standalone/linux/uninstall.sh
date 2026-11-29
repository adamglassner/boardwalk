#!/usr/bin/env bash
# Removes BoardHawk Server. Your data in /var/lib/boardhawk-server is kept unless you add --delete-data.
#   sudo boardhawk-server-uninstall  (or sudo ./uninstall.sh from the download)
#   sudo ./uninstall.sh                 remove the server, keep the data
#   sudo ./uninstall.sh --delete-data   remove the server and every account and synced record on it
set -euo pipefail
if [ "$(id -u)" -ne 0 ]; then echo "Run this with sudo: sudo ./uninstall.sh"; exit 1; fi
purge=false
[ "${1:-}" = "--delete-data" ] && purge=true
systemctl disable --now boardhawk-server 2>/dev/null || true
rm -f /etc/systemd/system/boardhawk-server.service
systemctl daemon-reload
rm -rf /opt/boardhawk-server
rm -f /usr/local/sbin/boardhawk-server-uninstall
if $purge; then
  rm -rf /var/lib/boardhawk-server
  userdel boardhawk 2>/dev/null || true
  echo "BoardHawk Server and its data were removed."
else
  echo "BoardHawk Server removed. Data kept in /var/lib/boardhawk-server (run with --delete-data to remove it too)."
fi
