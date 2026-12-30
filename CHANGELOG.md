# Changelog

This project uses [semantic versioning](https://semver.org). Until 1.0.0, a minor version may change template paths or parameters.

## 0.1.0 - unreleased

First version meant to be pinned from other repositories.

### Added
- Build templates for .NET, Python and Angular
- Deploy templates for App Service: zip (.NET, static files) and Python
- `pool`, `preSteps` and `postSteps` on every build template
- Health check that looks up the app's real address, with `healthUrl` to override it
- `appType` for Windows App Service apps
- Example app `orders-api` with CI, a Dev, QA, UAT and Prod release, and feature slots

### Changed
- Job templates moved to `jobs/build/` and `jobs/deploy/`
- `resourceGroup` is now required by both deploy templates
- `dev.yml` and `prod.yml` moved from `templates/variables/` to the example app
- Default .NET SDK is 10.x, and the default Node version is 24.x
- Manual releases use the latest CI run on `main`

### Fixed
- Python web apps can be deployed to App Service
- Python tests run with the app's dependencies installed
- .NET restore uses the repository's `nuget.config`, and test projects are restored
