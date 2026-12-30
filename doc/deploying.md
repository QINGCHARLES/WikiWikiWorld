# Deploying a release

How a code change reaches production. Every release since November 2026 has followed this procedure. The host itself is
described in [server-rebuild.md](server-rebuild.md), and schema changes in
[database-maintenance.md](database-maintenance.md).

**The image is built on the production host, not on the development PC.** The development PC has no Docker. The
committed source is piped to the host as a tar archive, and the host's BuildKit builds it with `deploy/Dockerfile` and
pushes it to GHCR. The host already holds GHCR push credentials (`~/.docker`) and a warm build cache. A build takes about
2–3 minutes on its two cores. The old VS Code release tasks, which built with local Docker, were removed on
2026-12-09.

Commands are Git Bash. `magazedia` is the SSH alias for `deploy@magazedia.wiki`.

## 1. Commit exactly what ships

- Commit only the release's changes. Other uncommitted work in the checkout stays out. If a file such as
  `PROJECT.md` holds unrelated edits, stage only the release's hunks.
- Only the commit is built (`git archive`), so nothing uncommitted can leak into the image.

## 2. Build and test a clean worktree

```sh
SHA=$(git rev-parse HEAD)
WT=<scratch>/wt
git worktree add --detach "$WT" "$SHA"
dotnet build "$WT/WikiWikiWorld.slnx" -c Release      # must be 0 warnings, 0 errors
cp src/WikiWikiWorld.Web/appsettings.Development.json "$WT/src/WikiWikiWorld.Web/"   # four CanonicalDomainMiddleware tests need it
dotnet test "$WT/WikiWikiWorld.slnx" -c Release
git worktree remove --force "$WT"
```

The running development servers lock `src/WikiWikiWorld.Web/bin`, so build in the worktree, not the checkout.

If the release needs a schema change, apply it with `deploy/db-update.sh` **before** starting the new container, as
[database-maintenance.md](database-maintenance.md) describes.

## 3. Name the release and pin the rollback

```sh
REL="release-$(date -u +%Y%m%dT%H%M%SZ)-${SHA:0:12}"
R=ghcr.io/qingcharles/wikiwikiworld
ssh magazedia "RUN=\$(docker inspect --format '{{.Image}}' wikiwikiworld) &&
  docker buildx imagetools create --prefer-index=false --tag $R:rollback-before-$REL $R@\$RUN &&
  docker tag \$RUN $R:rollback-before-$REL"
```

This tags the image now running as `rollback-before-<release>`, both in GHCR and on the host. `update.sh` keeps the
newest three `rollback-before-*` images on the host. GHCR keeps all of them.

## 4. Build on the host and push

```sh
F=src/WikiWikiWorld.Web/wwwroot/fonts/licensed
ls $F/*.woff2 | wc -l      # must be 10
git archive --format=tar --prefix=$F/ $(printf -- '--add-file=%s ' $F/*.woff2) --prefix= "$SHA" | ssh magazedia "docker buildx build --platform linux/amd64 \
  -f deploy/Dockerfile --label org.opencontainers.image.revision=$SHA \
  --tag $R:$REL --tag $R:latest --push -"
```

Run this in the checkout that holds the licensed Lyon fonts. They are the one thing in the image that is not in the
commit: this repository is public and the licence does not allow publishing them, so `git archive` adds them as extra
files. If they are missing, make them with `python scripts/split_lyon_fonts.py`. A build without them succeeds, but
Magazedia goes back to the cut-down fonts. The GHCR package must stay private for the same reason.

The trailing `-` reads the build context from standard input. Note the manifest digest that the push reports, for the
release note.

## 5. Swap the container

```sh
ssh magazedia /home/deploy/update.sh
```

`update.sh` pulls `latest`, replaces the container, and removes superseded images. See
[server-rebuild.md](server-rebuild.md#homedeployupdatesh).

## 6. Verify production

```sh
ssh magazedia 'docker inspect --format "{{.Image}} {{.State.Status}} restarts={{.RestartCount}} user={{.Config.User}} rev={{index .Config.Labels \"org.opencontainers.image.revision\"}}" wikiwikiworld'
ssh magazedia 'docker logs --since 5m wikiwikiworld 2>&1 | grep -E "fail:|crit:|Unhandled"'   # expect nothing
for u in https://en.magazedia.com/ https://ja.magazedia.com/ https://magazedia.com/ https://en.cinepedia.wiki/ https://en.magazedia.com/api/downloads; do
  printf "%s %s\n" "$(curl -s -o /dev/null -w '%{http_code}' "$u")" "$u"; done   # 200s; api/downloads 401
curl -s https://en.magazedia.com/ | grep -c 'fonts/licensed/'   # more than 0; 0 means the build left out the fonts
```

Expect UID 1654, zero restarts and the right revision. Then check the change itself on a live page that exercises it.

## 7. Record it

- Write `doc/release-<topic>-<date>.md`. Include the commit, the start time, the image table (release tag and digest,
  rollback tag and digest), the verification, and the two rollback commands. Copy the shape of the latest one.
- Add a line to the matching `PROJECT.md` entry: "Deployed <date> as `<release>`; see [verification and
  rollback](doc/release-….md)".
- Commit both. Leave the commits local unless told to push.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-<release>'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@<previous digest>'
```

The second command moves `latest` back, so a later plain `update.sh` does not bring the bad release back.
