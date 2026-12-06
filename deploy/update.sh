#!/usr/bin/env bash
# Pull the published image and replace the running wikiwikiworld container.
# Installed on the host as /home/deploy/update.sh; see doc/server-rebuild.md.
set -euo pipefail

# Optional argument: an image reference to run instead of :latest, e.g. a previous image ID for rollback.
IMAGE="${1:-ghcr.io/qingcharles/wikiwikiworld:latest}"
# Host-only secrets (JwtSettings__Secret=...), mode 600. Never commit this file.
SECRETS_FILE="/home/deploy/secrets/wikiwikiworld.env"

# Check everything the new container needs before touching the running one.
if [[ ! -r "$SECRETS_FILE" ]] || ! grep -q '^JwtSettings__Secret=.\{32,\}' "$SECRETS_FILE"; then
    echo "Missing or incomplete $SECRETS_FILE; the running container was left alone." >&2
    exit 1
fi

if [[ $# -eq 0 ]]; then
    echo "Pulling $IMAGE..."
    docker pull "$IMAGE"
else
    docker image inspect "$IMAGE" > /dev/null
fi

# The image the running container was started from, kept by the cleanup below so it can be restarted at once.
PREVIOUS_IMAGE_ID=$(docker inspect --format '{{.Image}}' wikiwikiworld 2>/dev/null || true)

echo "Stopping old container..."
docker stop wikiwikiworld || true
docker rm wikiwikiworld || true

echo "Starting..."
# --log-opt caps the json-file log at 3 x 10MB. Without it the container log grows
# without bound for the life of the container.
docker run -d \
  --name wikiwikiworld \
  --restart unless-stopped \
  --log-opt max-size=10m \
  --log-opt max-file=3 \
  --env-file "$SECRETS_FILE" \
  -p 80:80 \
  -p 443:443 \
  -v /opt/wiki/certs:/app/certs \
  -v /opt/wiki/data:/app/data \
  "$IMAGE"

# Every release adds a 350-520 MB image, and each rollback-before-* tag pins another, so superseded app images are
# removed after each deploy. Kept: the image now running, the one it replaced, the newest KEEP_ROLLBACKS
# rollback-before-* images and any image a container still uses. Every removed image is still in GHCR and can be
# pulled again. Only the app's repositories are touched: other images, such as python:3.14-slim, which db-update.sh
# runs with --pull=never, stay. A cleanup failure is reported but never fails the deploy.
KEEP_ROLLBACKS=3
APP_REPOSITORIES=(ghcr.io/qingcharles/wikiwikiworld qingcharles/wikiwikiworld)

prune_old_app_images() {
    local -A Keep=()
    local Id Tag Running Repository
    Running=$(docker inspect --format '{{.Image}}' wikiwikiworld) || return 1
    Keep[$Running]=1
    [[ -n "$PREVIOUS_IMAGE_ID" ]] && Keep[$PREVIOUS_IMAGE_ID]=1
    while read -r Id; do
        Keep[$Id]=1
    done < <(docker ps -aq | xargs -r docker inspect --format '{{.Image}}')
    # The tags' UTC timestamps sort chronologically.
    while read -r Tag Id; do
        Keep[$Id]=1
    done < <(docker images --no-trunc --format '{{.Tag}} {{.ID}}' "${APP_REPOSITORIES[0]}" | grep '^rollback-before-' | sort -r | head -n "$KEEP_ROLLBACKS")

    for Id in $(for Repository in "${APP_REPOSITORIES[@]}"; do docker images --no-trunc -q "$Repository"; done | sort -u); do
        [[ -n "${Keep[$Id]:-}" ]] && continue
        if docker rmi -f "$Id" > /dev/null; then
            echo "Removed old image ${Id:7:12}"
        else
            echo "Could not remove old image ${Id:7:12}" >&2
        fi
    done
}

echo "Removing superseded images..."
prune_old_app_images || echo "Image cleanup failed; the new container is running." >&2

echo "Done! WikiWikiWorld is live."
