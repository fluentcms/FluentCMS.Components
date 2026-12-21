# 0024. The site takes the address of the gallery

Status: accepted, 21 December 2026.

## Context

The gallery has been online at `https://components.fluentcms.com` since [record 0023](0023-gallery-on-a-cloudflare-worker.md). It is the browser-test target and shows every state of every component. It is not written for a reader who wants to install the library.

The public site is now a repository of its own, [FluentCMS.Components.Docs](https://github.com/fluentcms/FluentCMS.Components.Docs). It references a published package, renders the documents that package carries, and serves them as Markdown for a coding agent. A reader who follows a link to the library should land there.

## Decision

- **The site is at `https://components.fluentcms.com`.** It is a Worker with static assets, named `fluentcms-components-site`, deployed from the Docs repository.
- **The gallery moves to `https://components-gallery.fluentcms.com`.** The Worker, its configuration and its workflow stay as record 0023 describes them. Only the custom domain changes.
- **The READMEs point at the site for documentation** and at the new address for the gallery.

A name one level under the zone was chosen over `gallery.components.fluentcms.com`, so that the certificate the zone already has covers it.

## Consequences

- A link to a page of the gallery at the old address, such as `/button`, no longer opens that page. The site answers it with its own page for an address it does not know.
- The README of a package already published still calls `components.fluentcms.com` the gallery. The link opens the site, which is the better place for that reader.
- The two deployments are in two repositories. The gallery must give up the address before the site can take it, so the gallery is deployed first.
