# azure-devops-pipeline-templates

Reusable Azure DevOps YAML templates for .NET, Python and Angular apps on Azure App Service. Build once, promote the same artifact through gated stages, give feature branches their own deployment slot, and verify every deployment.

> **Status:** reference implementation with synthetic names (`orders-api`), written from scratch and not based on any employer's or client's pipelines. The YAML passes lint and static checks, and the build and deploy scripts are tested locally. It has not been run against a live Azure DevOps organization, so try it in a test project first.

## Contents

- [Architecture](#architecture)
- [How the multi-stage pipeline works](#how-the-multi-stage-pipeline-works)
- [How the templates fit together](#how-the-templates-fit-together)
- [What each template does](#what-each-template-does)
- [Feature branch slots](#feature-branch-slots)
- [Quick start](#quick-start)
- [Customize it](#customize-it)
- [Template reference](#template-reference)
- [Security](#security)
- [Troubleshooting](#troubleshooting)
- [Limits and roadmap](#limits-and-roadmap)

## Architecture

```mermaid
flowchart TB
  dev([Developer]) -->|push| repo[Repository<br/>app code, thin pipelines, shared templates]

  subgraph ado[Azure DevOps]
    ci[CI pipeline<br/>Microsoft-hosted agent]
    art[(One artifact per CI run)]
    slotp[Feature slot pipeline<br/>Microsoft-hosted agent]
    reldev[Release: Dev stage<br/>Microsoft-hosted agent]
    relqa[Release: QA stage<br/>approval first]
    reluat[Release: UAT stage<br/>approval first]
    relprod[Release: Prod stage<br/>approval first, self-hosted agent]
  end

  subgraph azure[Azure]
    slots[Dev App Service<br/>slots s1 to s7]
    appdev[Dev App Service<br/>main site]
    appqa[QA App Service]
    appuat[UAT App Service]
    appprod[Prod App Service]
  end

  repo --> ci
  ci -->|build and test once| art
  art -->|feature-s1 to s7| slotp
  art -->|main| reldev
  reldev -->|healthy| relqa
  relqa -->|healthy| reluat
  reluat -->|healthy| relprod
  slotp -->|deploy and verify| slots
  reldev -->|deploy and verify| appdev
  relqa -->|same artifact| appqa
  reluat -->|same artifact| appuat
  relprod -->|same artifact| appprod
```

| Part | Role |
| --- | --- |
| CI pipeline | Builds and tests once, then publishes one artifact |
| Release pipeline | Downloads that artifact and deploys it stage by stage. It never rebuilds |
| Feature slot pipeline | Deploys a feature branch to its own slot before merging |
| Environments | Hold the approvals and checks, outside the YAML |
| Service connections | Sign in to Azure, one per environment |
| Self-hosted agents | Reach the production network, selected by a demand |

## How the multi-stage pipeline works

The work is split into two pipelines, so a release can be repeated or rolled back without building again.

```mermaid
flowchart TD
  push([Merge to main]) --> restore

  subgraph CI[orders-api-ci]
    restore[Restore] --> test[Test]
    test -->|pass| package[Publish and zip]
    package --> artifact[(Artifact: drop)]
  end

  test -->|fail| stop1([Stop: nothing is published])
  artifact -->|CI run completes on main| d1

  subgraph REL[orders-api-release]
    d1[Dev<br/>deploy and check health] -->|healthy| g1{QA approved?}
    g1 -->|approved| q1[QA<br/>same artifact, check health]
    q1 -->|healthy| g2{UAT approved?}
    g2 -->|approved| u1[UAT<br/>same artifact, check health]
    u1 -->|healthy| g3{Prod approved?}
    g3 -->|approved| p1[Prod<br/>same artifact, check health]
  end

  p1 -->|healthy| done([Released])
```

The path is the same at every gate:

| What happens | Result |
| --- | --- |
| The health check fails | The stage fails, and later stages do not start |
| An approval is rejected | The stage does not run, and nothing is deployed to it |
| An approval times out | The stage is skipped, and so are the stages after it. Retry the stage to ask again |
| Prod fails its health check | The job fails. Redeploy the last good run, as described under rollback |

| Stage | Starts when | Environment | Agent | Gate |
| --- | --- | --- | --- | --- |
| Build | Push to `main` or `feature-s*` | none | Microsoft-hosted | Tests must pass |
| Dev | CI completes on `main` | `orders-dev` | Microsoft-hosted | None by default |
| QA | Dev succeeds | `orders-qa` | Microsoft-hosted | Approval you add |
| UAT | QA succeeds | `orders-uat` | Microsoft-hosted | Approval you add |
| Prod | UAT succeeds | `orders-prod` | Self-hosted, demand `TargetEnvironment -equals PROD` | Approval you add |

### What makes it work

1. **Pipeline resource.** `release.yml` declares the CI pipeline as `resources: pipelines` with the alias `ci`. A completed CI run on `main` starts the release, and `download: ci` fetches the artifact of that exact run.
2. **Stage order.** Each stage names the one before it in `dependsOn`, so it starts only after that stage succeeds, including its health check.
3. **Deployment jobs.** Each deploy template uses a `deployment` job tied to an environment. Azure DevOps evaluates the checks on that environment before the stage starts. A plain `job` would bypass them.
4. **Variable layers.** The shared `common.yml` loads for the whole pipeline. Each stage adds the app's own file, such as `variables/dev.yml`.
5. **Compile time and run time.** `${{ }}` is resolved when the run is created, so templates and conditions are fixed by then. `$( )` is resolved while the job runs. Keep service connection names literal or as template parameters.

### Manual runs and rollback

- **Manual run:** the release uses the latest successful CI run on `main`, because the resource sets `branch: main`.
- **Rollback:** select **Run pipeline**, then **Resources**, pick the last good CI run, and release it. Approvals still apply. This works only while that run and its artifact are retained, so set retention to match how far back you need to go.

## How the templates fit together

```mermaid
flowchart LR
  subgraph P[pipelines/orders-api]
    ci[ci.yml]
    rel[release.yml]
    slot[feature-slot.yml]
  end

  subgraph B[templates/jobs/build]
    dotnet[dotnet.yml]
    python[python.yml]
    angular[angular.yml]
  end

  subgraph D[templates/jobs/deploy]
    zip[appservice-zip.yml]
    pyd[appservice-python.yml]
  end

  subgraph S[templates/steps]
    url[resolve-app-url.yml]
    health[verify-health.yml]
  end

  ci --> dotnet
  rel --> zip
  slot --> zip
  zip --> url
  pyd --> url
  zip --> health
  pyd --> health
```

The example app is .NET. The Python and Angular templates are ready to use but have no example pipeline yet.

Nothing under `templates/` names an app, an environment or a resource group. Those values live with the app, in `pipelines/orders-api/`, so many apps can share one copy of the templates.

Variables are layered on top. `common.yml` is shared, and the others belong to the app:

| Pipeline | Whole pipeline | Each stage |
| --- | --- | --- |
| `ci.yml` | `common.yml` | |
| `release.yml` | `common.yml` | `dev.yml`, `qa.yml`, `uat.yml` or `prod.yml` |
| `feature-slot.yml` | `common.yml`, `dev.yml` | |

| App | Build with | Deploy with |
| --- | --- | --- |
| .NET | `build/dotnet.yml` | `deploy/appservice-zip.yml` |
| Python web app | `build/python.yml` | `deploy/appservice-python.yml` |
| Python Function App | `build/python.yml` with `target: functions` | Your own Functions deploy job |
| Angular | `build/angular.yml` | `deploy/appservice-zip.yml`, with a static file server on the app |

```text
.
├── templates/                reusable, no app names inside
│   ├── jobs/build/           dotnet.yml, python.yml, angular.yml
│   ├── jobs/deploy/          appservice-zip.yml, appservice-python.yml
│   ├── steps/                resolve-app-url.yml, verify-health.yml
│   └── variables/            common.yml
├── pipelines/orders-api/     example app: ci.yml, release.yml, feature-slot.yml
│   └── variables/            dev.yml, qa.yml, uat.yml, prod.yml
├── src/, tests/              small .NET app, so the example builds as is
└── docs/                     design.md, adr/
```

## What each template does

### Build

| Step | .NET | Python | Angular |
| --- | --- | --- | --- |
| Set up | .NET SDK | Python version | Node version |
| Install | `restore` | `pip install -r requirements.txt` | `npm ci` |
| Test | `dotnet test` | `pytest`, passes if there are no tests | `npm test` |
| Package | `dotnet publish`, zipped | Source and `requirements.txt` | Production build, checked for `index.html` |
| Publish | Artifact `drop` | Artifact `drop` | Artifact `drop` |

A failed step ends the job before anything is published.

### Deploy

```mermaid
flowchart TD
  start([Stage starts after its checks pass]) --> dl[Download the artifact from the CI run]
  dl --> kind{Which template?}

  kind -->|appservice-zip| z1[Deploy the zip and set<br/>WEBSITE_RUN_FROM_PACKAGE = 1]

  kind -->|appservice-python| p1{App settings already right?}
  p1 -->|no| p2[Turn on build automation,<br/>remove run-from-package,<br/>set the startup command]
  p2 --> p3
  p1 -->|yes| p3[Deploy the zip:<br/>App Service installs requirements.txt]

  z1 --> look[Look up the app's address]
  p3 --> look
  look --> hc[Request the health URL]
  hc --> ok{HTTP 200?}
  ok -->|yes| pass([Job succeeds])
  ok -->|no| tries{Attempts left?}
  tries -->|yes, wait 10 s| hc
  tries -->|no, after 12| failed([Job fails and later stages do not run])
```

The address is looked up because new App Service apps have a random string in their hostname. Pass `healthUrl` to check a custom domain instead.

Python has its own template because App Service does not support run-from-package for Python apps. Its dependencies are installed separately in each environment, so pin every version in `requirements.txt`.

## Feature branch slots

Push a branch named `feature-s1` to `feature-s7` and it deploys to the slot with the same number on the Dev app.

```mermaid
flowchart LR
  b([Push feature-s3]) --> ci[CI builds the branch]
  ci --> m{Name matches<br/>feature-s1 to s7?}
  m -->|yes| s[Deploy to slot s3]
  s --> u([The slot's own URL,<br/>printed in the log])
  m -->|no| x([Fail with a clear message])
```

Create the slots first. Slots share the App Service plan's resources, and deployment slots need the Standard tier or higher.

## Quick start

**You need:** an Azure DevOps project, an Azure subscription with an App Service for each environment, and permission to create service connections.

1. **Get the code.** Fork or import this repository. It includes a small .NET app, so CI can run before you add your own.
2. **Rename.** Replace `orders-api`, `sc-orders-*`, `app-orders-api-*` and `rg-orders-*` in `pipelines/`. Leave `templates/` alone.
3. **Add service connections.** Create `sc-orders-dev`, `sc-orders-qa`, `sc-orders-uat` and `sc-orders-prod`. Use workload identity federation, limited to that environment's resource group.
4. **Create the environments** `orders-dev`, `orders-feature`, `orders-qa`, `orders-uat` and `orders-prod` under **Pipelines > Environments**. Do this before the first release: Azure DevOps creates a missing environment by itself, with no approval on it.
5. **Add the gates.** On `orders-qa`, `orders-uat` and `orders-prod`, open **Approvals and checks** and add an approval:

   | Setting | Suggested value |
   | --- | --- |
   | Approvers | Two named people. If you add one group, a single member can approve |
   | Timeout | 2 hours, so an old approval cannot release later |
   | Approve own runs | Off |

6. **Prepare the Prod agent.** Add an agent to `pool-orders-selfhosted` with the capability `TargetEnvironment` set to `PROD`. For a hosted agent, delete the `pool:` block from the Prod stage.
7. **Create three pipelines** from the files in `pipelines/orders-api/`. Name the first one `orders-api-ci`, because the other two refer to that name.
8. **Add a health endpoint.** The app must answer 200 on `/healthz`, or pass a different `healthPath`.
9. **Push to `main`.** CI runs, Dev deploys, and QA waits for approval.

Don't need four environments? See [Change the stages](#change-the-stages).

## Customize it

### Use the templates from another repository

```yaml
resources:
  repositories:
    - repository: templates
      type: github
      name: Aurelumis-Labs/azure-devops-pipeline-templates
      endpoint: github-connection      # your GitHub service connection
      ref: refs/tags/v0.1.0            # pin a release, so updates never surprise you

stages:
  - stage: Build
    jobs:
      - template: templates/jobs/build/python.yml@templates
        parameters:
          workingDirectory: src/api
          pythonVersion: '3.13'
```

Pick a tag from the repository's releases and read the [changelog](CHANGELOG.md) before moving to a newer one. To follow your own changes, fork the repository and point `name` at the fork.

### Use your own agents and private feeds

```yaml
- template: ../../templates/jobs/build/dotnet.yml
  parameters:
    projectPath: src/Orders.Api/Orders.Api.csproj
    pool:
      name: pool-build-linux
      demands:
        - Agent.OS -equals Linux
    preSteps:
      - task: NuGetAuthenticate@1
    postSteps:
      - script: ./scripts/scan.sh
        displayName: Company scan
```

For Python use `PipAuthenticate@1`, and for Angular use `npmAuthenticate@0`. Self-hosted build agents need Bash and access to your package feeds. Karma tests also need Chrome.

### Deploy a Python app

```yaml
- template: ../../templates/jobs/deploy/appservice-python.yml
  parameters:
    jobName: deploy_dev
    environment: orders-dev
    azureSubscription: sc-orders-dev
    resourceGroup: rg-orders-dev
    appName: app-orders-api-dev
    startupCommand: gunicorn -w 2 -k uvicorn.workers.UvicornWorker -b 0.0.0.0:8000 main:app
```

The startup command shown is for FastAPI. App Service detects Flask and Django apps with standard file names, and FastAPI on Python 3.14 and later.

### Change the stages

**Rename.** Many teams say TST for QA, or STG for UAT. Change the `stage:` name, the `environment`, `azureSubscription` and `appName` values, and the variables file name. Then update `dependsOn` in the next stage.

**Remove.** Delete the stage, and point the next stage's `dependsOn` at the one before it. For Dev and Prod only, delete QA and UAT, and set Prod to `dependsOn: Dev`.

**Add.** Copy an existing stage and its variables file, then create the environment with an approval:

```yaml
- stage: PreProd
  dependsOn: UAT
  variables:
    - template: variables/preprod.yml
  jobs:
    - template: ../../templates/jobs/deploy/appservice-zip.yml
      parameters:
        jobName: deploy_preprod
        environment: orders-preprod
        azureSubscription: sc-orders-preprod
        resourceGroup: $(resourceGroup)
        appName: app-orders-api-preprod
```

## Template reference

Parameters in **bold** are required.

### `jobs/build/dotnet.yml`

| Parameter | Default | Purpose |
| --- | --- | --- |
| **`projectPath`** | | Project to restore and publish |
| `testProjects` | `**/*Tests.csproj` | Test projects |
| `sdkVersion` | `10.x` | .NET SDK |
| `jobName` | `build` | Job name |
| `artifactName` | `drop` | Artifact name |

### `jobs/build/python.yml`

| Parameter | Default | Purpose |
| --- | --- | --- |
| **`workingDirectory`** | | Folder with `requirements.txt` |
| `pythonVersion` | `3.11` | Match the App Service runtime |
| `target` | `appservice` | `appservice` or `functions` |
| `jobName` | `build` | Job name |
| `artifactName` | `drop` | Artifact name |

### `jobs/build/angular.yml`

| Parameter | Default | Purpose |
| --- | --- | --- |
| **`distPath`** | | Folder with `index.html`, such as `dist/my-app/browser` |
| `workingDirectory` | `.` | Folder with `package.json` |
| `nodeVersion` | `24.x` | Node version |
| `runTests` | `true` | Run `npm test` |
| `testArguments` | `--watch=false` | Karma projects also need `--browsers=ChromeHeadless` |
| `buildConfiguration` | `production` | Angular configuration |
| `jobName` | `build` | Job name |
| `artifactName` | `drop` | Artifact name |

### Shared by every build template

| Parameter | Default | Purpose |
| --- | --- | --- |
| `pool` | `ubuntu-latest` | Agent pool, with demands if needed. The agent must run Linux |
| `preSteps` | `[]` | Steps to run first, such as signing in to a private feed |
| `postSteps` | `[]` | Steps to run after packaging and before publishing, such as a scan |

### `jobs/deploy/appservice-zip.yml` and `jobs/deploy/appservice-python.yml`

| Parameter | Default | Purpose |
| --- | --- | --- |
| **`jobName`** | | Job name |
| **`environment`** | | Azure DevOps environment that holds the approvals |
| **`azureSubscription`** | | Service connection name |
| **`appName`** | | App Service name |
| **`resourceGroup`** | | Resource group of the app |
| `appType` | `webAppLinux` | Zip template only. Use `webApp` for a Windows app |
| `startupCommand` | empty | Python template only. Empty keeps the current setting |
| `useSlot`, `slotName` | `false`, empty | Deploy to a slot |
| `resourceAlias` | `ci` | Alias of the pipeline resource |
| `artifactName` | `drop` | Artifact to download |
| `pool` | `ubuntu-latest` | Agent pool, with demands if needed |
| `dependsOn` | `[]` | Jobs to wait for |
| `healthPath` | `/healthz` | Path that must answer 200 |
| `healthUrl` | empty | Full URL to check instead, such as a custom domain. Skips the address lookup |

### `steps/resolve-app-url.yml`

| Parameter | Default | Purpose |
| --- | --- | --- |
| **`azureSubscription`** | | Service connection name |
| **`resourceGroup`** | | Resource group of the app |
| **`appName`** | | App Service name |
| `slotName` | empty | Slot to look up |

It sets the variable `appUrl` for later steps in the job. The agent needs the Azure CLI.

### `steps/verify-health.yml`

| Parameter | Default | Purpose |
| --- | --- | --- |
| **`url`** | | URL to check |
| `attempts` | `12` | Number of tries |
| `delaySeconds` | `10` | Wait between tries |

### Variables

| File | Holds |
| --- | --- |
| `templates/variables/common.yml` | Artifact name, health path and tool versions |
| `pipelines/orders-api/variables/` | One file per environment, with the app's resource group |

The example passes only `artifactName` from `common.yml`. To set tool versions there too, pass them on, for example `sdkVersion: $(dotnetSdkVersion)`.

## Security

- **No secrets in YAML.** Keep them in Key Vault or secret variables, and let the app read Key Vault with a managed identity.
- **Least privilege.** Use one service connection per environment, limited to its resource group. The Python deploy also needs to change app settings.
- **Approvals cannot be edited in a pull request,** because they live on the environment.
- **Protect the connection too.** Add checks to `sc-orders-prod`, so a new pipeline cannot use it to bypass the environment.
- **Private targets** need a self-hosted agent inside the network, also for the health check. Install the Azure CLI on it.
- **Extension steps run with the job's permissions.** Review `preSteps` and `postSteps` like any other pipeline code.

## Troubleshooting

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| Release does not start after CI | The CI pipeline has a different name, or `release.yml` is not on the pipeline's default branch | Match `source:` to the CI pipeline's name and check the default branch |
| A stage deployed without asking | No approval on its environment, often because Azure DevOps created it | Add it under **Approvals and checks** |
| A stage is skipped | Its approval timed out, or the stage before it was skipped | Retry the first skipped stage |
| "No agent found" or the job waits | No online agent has the capability | Set `TargetEnvironment` to `PROD` on an agent in the pool |
| Health check fails after 12 tries | Slow start, wrong path, or a private app | Check the app log, then `healthPath`, `healthUrl` and the agent's network |
| Python site shows the default page | App Service did not find the app | Set `startupCommand` |
| "No index.html" in an Angular build | Wrong `distPath` | Use the path printed in the log |

## Limits and roadmap

**Agents:** the templates use Bash, so build and deploy agents must run Linux. The app itself can run on Windows with `appType: webApp`. .NET Framework is not covered.

**Not included today:** infrastructure provisioning, database migrations, container and Kubernetes deployments, and slot cleanup.

**Planned:**

- Matrix builds that test several runtime versions and publish one artifact
- FastAPI, Flask and Django templates with sample apps
- Stage templates, optional security scans, container deployment and a stable `v1.0.0`

## Moving from the old layout

| Before | Now |
| --- | --- |
| `templates/jobs/build-dotnet.yml` | `templates/jobs/build/dotnet.yml` |
| `templates/jobs/build-python.yml` | `templates/jobs/build/python.yml` |
| `templates/jobs/deploy-appservice-zip.yml` | `templates/jobs/deploy/appservice-zip.yml` |
| `templates/variables/dev.yml`, `prod.yml` | `pipelines/orders-api/variables/` |

Both deploy templates now require `resourceGroup`. The Python build no longer packs dependencies by default. Set `target: functions` to keep the Function App package. The .NET default SDK is now 10.x.

## More

- [Changelog](CHANGELOG.md)
- [Design notes](docs/design.md)
- [ADR-0006: Build once, deploy many](docs/adr/0006-build-once-deploy-many-feature-slots.md)
- [ADR-0010: Split build and deploy templates](docs/adr/0010-split-build-and-deploy-templates.md)

## Credit

The layered template approach was learned from [TheYAMLPipelineOne](https://github.com/JFolberth/TheYAMLPipelineOne) by JFolberth (MIT). This library is written from scratch and organizes its layers differently.

## License

MIT
