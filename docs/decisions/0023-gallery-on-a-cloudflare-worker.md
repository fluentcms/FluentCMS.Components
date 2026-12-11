# 0023. The gallery on a Cloudflare Worker

Status: accepted, 11 December 2026.

## Context

The gallery is a Blazor WebAssembly application that also runs as a static site (CONTRIBUTING.md, The static site). It was served by GitHub Pages at `https://fluentcms.github.io/FluentCMS.Components/`. GitHub Pages answers an address that is no file with `404.html`, so the workflow copied `index.html` there: the address of every page but the first opened the application with status 404, which a reader does not see and a crawler or a link checker does. The site also lived under the name of the repository, so the workflow rewrote the `<base>` of `index.html`.

The project already has the `fluentcms.com` zone on Cloudflare. A Worker with static assets and no script is free, and its limits on the Free plan, 20,000 files and 25 MiB a file, are far above the site: about 200 files, the largest under 3 MiB. Issue 336 asks for the gallery at `https://components.fluentcms.com`.

## Decision

- **A Worker with static assets only**, named `fluentcms-components-gallery` and described by `gallery/wrangler.jsonc`. It has no script, so nothing runs but Cloudflare's serving of files.
- **An address that is no file answers `index.html` with 200**, through `not_found_handling: single-page-application`.
- **The site is at the root of its own subdomain**, `components.fluentcms.com`, a custom domain of the Worker. `index.html` keeps `<base href="/" />`, and the workflow no longer rewrites it.
- **One address.** The `workers.dev` address and the preview addresses are off.
- **The workflow deploys on a push to `main`** with a pinned version of Wrangler, from a job that runs in the `gallery` environment, may deploy from `main` alone, and is the only job that sees the token and the account ID. A pull request builds the site and deploys nothing, as before.

Other ways were weighed:

- **GitHub Pages with a custom domain.** It would put the site at the root, but deep links would still answer 404.
- **Cloudflare Pages.** It serves a single-page application with 200 too, but Cloudflare's documentation leads from Pages to Workers with static assets, and a Worker gives the same result with one configuration file kept in the repository.

## Consequences

- Deep links answer 200, and the site is at the root of its own subdomain.
- The cost is one stored token: an API token of the Cloudflare account, with **Workers Scripts · Edit** on the account and **Workers Routes · Edit** on the `fluentcms.com` zone, kept as a secret of the `gallery` environment. A maintainer creates it once and replaces it when it expires or leaks.
- The repository no longer deploys to GitHub Pages, and the github.io address goes away once Pages is turned off.
- A link from one page of the gallery to another stays relative, so the site still works from a folder.
