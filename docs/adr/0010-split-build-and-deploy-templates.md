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
4. Paths change before the first tagged release, with no compatibility copies.

## Alternatives considered

- One folder with prefixes: no path change, but the list keeps growing.
- One deploy template with a runtime switch: fewer files, but two different deployment methods behind one set of parameters.
- Ship a prebuilt virtual environment: keeps dependencies fixed, but depends on matching the App Service image and paths.
- Containers only: the strictest form of build once, but too much to require of small apps. Planned as an option.

## Consequences

**Benefits:** New languages and targets have an obvious place. Python web apps can be deployed.

**Costs and risks:** Existing consumers must update paths. For Python, build once covers the source and not the installed dependencies, so versions must be pinned. Deployments take longer and need access to the package index. The deploy identity must be able to change app settings.

## Non-goals

Matrix builds, framework templates, container deployment.

## Validation criteria

Every template path resolves. In a scratch subscription, a Flask app deploys to a site and to a slot, answers the health check, and a second deployment changes no settings.
