# azure-devops-pipeline-templates

A reference library of reusable Azure DevOps YAML templates: build once, promote the same artifact through environments, deploy feature branches to dedicated App Service slots, and verify every deployment.

> Status: reference implementation with synthetic names (`orders-api`). It is written from scratch and is not based on any employer's or client's pipelines. It has not been run against a live Azure DevOps organization, so expect to adjust service connection names and environment settings.

## What this demonstrates

- **Template library, thin pipelines.** Applications call shared job, step and variable templates with a few parameters.
- **Build once, deploy many.** CI publishes one versioned artifact; release pipelines consume it through a `resources: pipelines` trigger.
- **Feature branch to slot mapping.** `feature-s1` to `feature-s7` deploy to slots `s1` to `s7` for isolated pre-merge testing.
- **Layered variables.** Shared plus per-environment values, with approvals attached to Azure DevOps environments.
- **Self-hosted agent selection by demand** for production.
- **Fail-fast verification** after every deployment.

## Layout

```text
templates/
  jobs/build/   dotnet, python, angular
  jobs/deploy/  appservice-zip (.NET, static files), appservice-python
  steps/        verify-health
  variables/    common, dev, prod
pipelines/
  orders-api/   ci.yml, release.yml, feature-slot.yml   (example consumers)
docs/design.md  principles, flow diagram, template reference
docs/adr/       decision records: 0006 build once and feature slots, 0010 folder split and Python deploys
```

## Use it

1. Create three pipelines from `pipelines/orders-api/`: `orders-api-ci`, `orders-api-release`, `orders-api-feature-slot`. The `source:` value in the release files must match the CI pipeline's name.
2. Create service connections `sc-orders-dev` and `sc-orders-prod` (or change the names).
3. Create environments `orders-dev`, `orders-feature`, `orders-prod` and add an approval check to prod.
4. Push to `main` for dev then prod; push `feature-s1` for slot `s1`.

## Design in one paragraph

Pipelines stay small because they only pass parameters. CI builds one artifact. Release stages download exactly that artifact, so promotion cannot introduce a different build. Environment differences live in variable layers and Azure DevOps environments. Slots give each feature branch its own live URL.

See [docs/design.md](docs/design.md).

## Moving from the old layout

The job templates moved. Update the paths in your pipelines:

| Before | Now |
| --- | --- |
| `templates/jobs/build-dotnet.yml` | `templates/jobs/build/dotnet.yml` |
| `templates/jobs/build-python.yml` | `templates/jobs/build/python.yml` |
| `templates/jobs/deploy-appservice-zip.yml` | `templates/jobs/deploy/appservice-zip.yml` |

The Python build no longer packs dependencies by default. Set `target: functions` to keep the Function App package. The .NET default SDK is now 10.x.

## Credit

The layered template approach was learned from [TheYAMLPipelineOne](https://github.com/JFolberth/TheYAMLPipelineOne) by JFolberth (MIT). This library is written from scratch and organizes its layers differently.

## License

MIT
