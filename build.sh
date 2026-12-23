#!/usr/bin/env bash
# Build and deploy to the "sunsetcalculator" container on the Portainer host.
# The container bind-mounts /var/web/sunrise as /app, so deploying means
# replacing those files and restarting it. The old files are backed up first.
set -euo pipefail
cd "$(dirname "$0")"

# Server login as user@host: from the environment, or a DEPLOY_HOST=... line in .env.
HOST=${DEPLOY_HOST:-$(sed -n 's/^DEPLOY_HOST=//p' .env 2>/dev/null || true)}
if [ -z "$HOST" ]; then
  echo "Set DEPLOY_HOST=user@host in .env first." >&2
  exit 1
fi
APP_DIR=/var/web/sunrise
CONTAINER=sunsetcalculator
TEST_URL=http://${HOST#*@}:5000/SunsetSunrise/GetSunData/55.67/12.56/Copenhagen
STAMP=$(date +%Y%m%d-%H%M%S)
STAGING=$APP_DIR.new-$STAMP
BACKUP=$APP_DIR.bak-$STAMP
PROJECT=src/SunsetSunriseCore
OUT=$PROJECT/bin/deploy

echo "== Building"
rm -rf "$OUT"
dotnet publish "$PROJECT/SunsetSunriseCore.csproj" -c Release -r linux-x64 --self-contained false -o "$OUT"

echo "== Uploading"
ssh "$HOST" "mkdir '$STAGING'"
scp -rq "$OUT"/* "$HOST:$STAGING/"

echo "== Backing up to $BACKUP and swapping files"
# Always start the container again, even if the backup or copy fails.
ssh "$HOST" "set -e
trap 'docker start $CONTAINER' EXIT
docker stop $CONTAINER
cp -a '$APP_DIR' '$BACKUP'
cp -r '$STAGING'/. '$APP_DIR'/
chmod +x '$APP_DIR/SunsetSunriseCore'
rm -rf '$STAGING'"

echo "== Checking"
for _ in $(seq 1 15); do
  if curl -fs -m 5 "$TEST_URL" | grep "BEGIN:VEVENT" >/dev/null; then
    echo "OK: new version is live. Backup: $BACKUP"
    exit 0
  fi
  sleep 1
done

echo "FAILED: no valid calendar from $TEST_URL" >&2
ssh "$HOST" "docker logs --tail 20 $CONTAINER" >&2 || true
echo "Roll back with:" >&2
echo "  ssh $HOST 'docker stop $CONTAINER && cp -a $BACKUP/. $APP_DIR/ && docker start $CONTAINER'" >&2
exit 1
