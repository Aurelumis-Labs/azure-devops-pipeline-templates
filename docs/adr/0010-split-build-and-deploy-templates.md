# ADR-0010: Split build and deploy templates, with a separate Python deploy

- **Status:** Proposed
- **Date:** 2026-12-29
- **Decision owner:** Avinash Padaki
- **Jira:** KAN-168
- **Repo / PR:** azure-devops-pipeline-templates (PR pending)

## Context

Build and deploy job templates shared one folder, which gets harder to read as languages and targets are added. The shared deploy job also set run-from-package for every app. App Service does not support that for Python, and the Python build packed dependencies in the Azure Functions layout, so a Python web app could not be deployed with this library.

## Decision

1. Job templates live in `templates/jobs/build/` and `templates/jobs/deploy/`. File names drop the `build-` and `deploy-` prefixes.
2. Python web apps use their own deploy template. App Service installs the dependencies during the deployment.
3. The Python build has a `target` parameter: `appservice` (default) or `functions`.
4. Nothing under `templates/` names an app, an environment or a resource group. Per-environment variable files live with each app.
5. Every build template takes `pool`, `preSteps` and `postSteps`, so a company can use its own agents, feeds and scans without editing the templates.
6. The health check looks up the app's address instead of building it from the name, because new App Service apps have a random string in their hostname.
7. Paths change before the first tagged release, with no compatibility copies.

## Alternatives considered

- One folder with prefixes: no path change, but the list keeps growing.
- One deploy template with a runtime switch: fewer files, but two different deployment methods behind one set of parameters.
- Ship a prebuilt virtual environment: keeps dependencies fixed, but depends on matching the App Service image and paths.
- Containers only: the strictest form of build once, but too much to require of small apps. Planned as an option.

## Consequences

**Benefits:** New languages and targets have an obvious place. Python web apps can be deployed.

**Costs and risks:** Existing consumers must update paths. For Python, build once covers the source and not the installed dependencies, so versions must be pinned. Deployments take longer and need access to the package index. The deploy identity must be able to read the app and, for Python, change its settings. Deploy agents need the Azure CLI. Extension steps run with the job's permissions, so they need review.

## Non-goals

Matrix builds, framework templates, container deployment.

## Validation criteria

Every template path resolves. In a scratch subscription, a Flask app deploys to a site and to a slot, answers the health check, and a second deployment changes no settings.
