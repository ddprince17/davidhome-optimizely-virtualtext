# Contributing to davidhome-optimizely-virtualtext

Thank you for considering contributing to davidhome-optimizely-virtualtext! We welcome contributions from everyone. Here are some guidelines to help you get started.

## How to Contribute

1. **Fork the repository**: Click the "Fork" button.

2. **Clone your fork**: Clone your forked repository to your local machine using the following command:
    ```sh
    git clone --origin github https://github.com/your-username/davidhome-optimizely-virtualtext.git
    ```

3. **Create a branch**: Create a new branch for your changes. Use a descriptive name for your branch.
    ```sh
    git checkout -b my-feature-branch
    ```

4. **Make your changes**: Make your changes to the codebase. Ensure your code follows the project's coding standards and includes appropriate tests.

5. **Commit your changes**: Commit your changes with a clear and concise commit message.
    ```sh
    git add .
    git commit -m "Add feature X"
    ```

6. **Push to your fork**: Push your changes to your forked repository.
    ```sh
    git push github my-feature-branch
    ```

7. **Open a pull request** on GitHub describing what changed and why.

## Code Review Process

- All submissions will be reviewed by the project maintainers.
- Feedback will be provided, and changes may be requested.
- Once your changes are approved, they will be merged into the main branch.

## GitHub Actions releases

Pull requests and branch pushes build both production frontends with `npm ci`, restore the locked solution, and build and pack in Release. CI checks the package versions, commit, assembly targets and both protected-module ZIPs. Disposable CMS12 and CMS13 consumers install the adapters from those packages and verify the ZIPs in their published sites. Both unit/MVC suites and both published Alloy browser suites must pass before deployment. Packages, test results and browser diagnostics are retained for seven days.

1. In GitHub **Settings → Environments**, create `production`. Only the deploy job requests an OIDC token. It exchanges the token for a one-hour NuGet key immediately before pushing the verified packages.
2. Set production deployment rules to allow all actual repository branches and exclude pull-request refs. Use **Protected branches only** if every branch is protected, or **Selected branches and tags** with branch rules covering the project's names and namespaces. For example, `*` covers top-level branch names and `release/*` covers one level under `release/`. Include each depth used and keep `refs/pull/*/merge` excluded. [GitHub environment rules](https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments#deployment-branches-and-tags)
3. Sign in to nuget.org as package owner `ddprince` and create a GitHub Actions Trusted Publishing policy. Set the repository owner to `ddprince17`, repository to `davidhome-optimizely-virtualtext`, workflow file to `ci.yml`, and environment to `production`. Allow new packages and new package versions with the glob `DavidHome.Optimizely.VirtualText*`. This covers the first publication of the CMS12 and CMS13 adapters for both VirtualText and Robots.txt. [NuGet policy settings](https://www.nuget.org/account/trustedpublishing) · [Microsoft setup guide](https://learn.microsoft.com/en-ca/nuget/nuget-org/trusted-publishing)
4. Allow the release job's `GITHUB_TOKEN` to write repository contents and create version tags. The workflow requests that permission only for the release job.

Every branch push that passes validation and the environment rules deploys the run's verified package artifact to nuget.org. A numbered branch such as `release/3.0.0` publishes only a matching `3.0.0-beta.N` version. A retry checks the public nuspecs and resumes with the missing packages. An existing version with different or missing commit provenance stops the deploy. Only a successful default-branch deployment creates a GitHub release at the pushed commit. GitVersion 6.5.1 supplies the bare `MajorMinorPatch` tag and the title `Release <version>`. The release body is the complete `CHANGELOG` from that commit. Tag pushes are ignored.
