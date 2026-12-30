# Design

## Principles

1. **Build once, deploy many.** CI produces one versioned artifact. Release pipelines consume it through a `resources: pipelines` reference and never rebuild it, so what was tested is what ships.
2. **Thin pipelines, shared templates.** An application pipeline only supplies parameters (project path, app name, environment). Build and deploy logic lives in `templates/`.
3. **Configuration is layered.** `templates/variables/common.yml` holds shared values. Each app keeps its own per-environment files next to its pipelines, such as `pipelines/orders-api/variables/dev.yml`. Nothing under `templates/` names an app or a resource group.
4. **Fail loudly.** Every deploy ends with a health check that fails the job if the target does not answer 200.
5. **Approvals live on environments**, not in pipeline logic. Attach checks to the Azure DevOps environments past Dev (`orders-qa`, `orders-uat`, `orders-prod`).

## Flow

```mermaid
flowchart LR
  push[push to main or feature-sN] --> ci[CI: build, test, publish artifact]
  ci -->|main| dev[Deploy dev]
  dev --> qa[Deploy QA: approval]
  qa --> uat[Deploy UAT: approval]
  uat --> prod[Deploy prod: approval, self-hosted pool]
  ci -->|feature-sN| slot[Deploy to slot sN]
```

## Feature branches to deployment slots

Each feature branch gets an isolated pre-merge test environment in a deployment slot.

| Branch | Slot |
| --- | --- |
| `feature-s1` | `s1` |
| `feature-s2` | `s2` |
| ... | ... |
| `feature-s7` | `s7` |

The deploy job looks up the slot's address and prints it, because new App Service apps have a random string in their hostname.

`feature-slot.yml` resolves the slot from the triggering branch name and fails if the branch does not match `feature-s1` to `feature-s7`. Slot count is a convention: create the slots you need and adjust the regular expression.

## Template reference

| Template | Purpose | Key parameters |
| --- | --- | --- |
| `jobs/build/dotnet.yml` | Restore, test, publish a .NET app and publish the artifact | `projectPath`, `testProjects`, `artifactName` |
| `jobs/build/python.yml` | Test and package a Python app for App Service or a Function App | `workingDirectory`, `pythonVersion`, `target` |
| `jobs/build/angular.yml` | Install, test, build and package an Angular app as static files | `distPath` (required), `workingDirectory`, `nodeVersion`, `testArguments` |
| `jobs/deploy/appservice-zip.yml` | Deploy a .NET or static artifact (run-from-package) to a site or slot, then verify health | `environment`, `appName`, `useSlot`, `slotName`, `pool` |
| `jobs/deploy/appservice-python.yml` | Deploy a Python artifact to a site or slot with build automation, then verify health | `environment`, `resourceGroup`, `appName`, `startupCommand`, `useSlot`, `slotName` |
| `steps/verify-health.yml` | Retry a URL until it returns 200 or fail | `url`, `attempts`, `delaySeconds` |
| `steps/resolve-app-url.yml` | Look up the default hostname of an app or slot and set `appUrl` | `resourceGroup`, `appName`, `slotName` |
| `variables/common.yml` | Shared values | none |

## Angular builds

- Set `distPath` to the folder that holds `index.html`. Angular 17 and later usually write it to `dist/<project>/browser`. The job fails early if the file is not there.
- `testArguments` defaults to `--watch=false`, which suits Vitest projects. Karma projects need `--watch=false --browsers=ChromeHeadless`.
- The artifact is static files only. To deploy it with `jobs/deploy/appservice-zip.yml`, the App Service needs a startup command that serves static files, and `healthPath` must be a path the site answers, such as `/`. Server-side rendering is not covered.

## Python on App Service

App Service does not support run-from-package for Python apps, so Python has its own deploy template.

- The artifact holds source and `requirements.txt`. App Service installs the dependencies during the deployment.
- The source is promoted unchanged, but dependencies are resolved in each environment. Pin every version in `requirements.txt`, including transitive ones, so each environment installs the same set. A container image is the stricter option.
- The template turns on `SCM_DO_BUILD_DURING_DEPLOYMENT` and removes `WEBSITE_RUN_FROM_PACKAGE` when it is set. Each change restarts the app, so later deployments skip them.
- `startupCommand` is needed when App Service cannot detect the app, such as FastAPI on Python 3.13 and earlier.
- If your Bicep or Terraform also manages app settings, set the same values there, or the next infrastructure run will undo them.

## Self-hosted agents

The prod stage selects a self-hosted pool and uses a demand (`TargetEnvironment -equals PROD`) so a job only lands on an agent that sits in the right network.

## Not in this repo

Infrastructure provisioning, secrets, and real service connection details. Service connection names here are placeholders and are literals on purpose: Azure DevOps resolves them when the run is queued.
