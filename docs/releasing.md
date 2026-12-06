# Releasing

A release is a tag `v<version>` (semantic versioning, `v0.2.0` or `v0.2.0-preview.1`). Pushing it runs
`.github/workflows/publish.yml`: the main test suite, `dotnet pack` with that version, the push of `Ycs` and its symbols to
nuget.org, the push of `Ycs` to GitHub Packages (`https://nuget.pkg.github.com/msallin/index.json`, which asks even
readers of a public package to sign in), and a GitHub release with the packages (a prerelease when the version has a
suffix).

```bash
git tag v0.1.0-preview.1 && git push origin v0.1.0-preview.1
```

nuget.org trusts the workflow through trusted publishing, so no API key is stored. Once, on nuget.org (account,
Trusted Publishing): add a policy for the repository owner `msallin`, repository `ycs`, workflow file `publish.yml`; and in
the repository settings, add the secret `NUGET_USER` with the nuget.org account name. A version cannot be pushed twice;
nuget.org can only unlist it.

`.github/workflows/publish-github-packages.yml` pushes a prerelease to GitHub Packages only (tag
`publish-<version>`), for trying a package without a nuget.org release.
