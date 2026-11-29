# Article editor width release, 2026-11-29

Production runs commit `f3dcf08` as `release-20261129T181047Z-f3dcf08`. The article editor and article hero share `--content-max-width`, currently 130ch. The default reading column remains 65ch.

All 481 Release tests and the localization check passed. The live home and article pages returned 200. Both editor routes redirected anonymous visitors to login. All three live stylesheets referenced the new variable. The authenticated editor was not visually inspected. The container ran as UID 1654 with zero restarts. All 22 production wiki help pages were Current.

GHCR latest and the release image resolve to `sha256:c15f1e0b03db25e081ef26fd26ff845898c44a2a60aaf39ba5f1751ff2835613`. The previous image was pinned on the host and in GHCR before deployment. To roll back the running container:

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T181047Z-f3dcf08'
```
